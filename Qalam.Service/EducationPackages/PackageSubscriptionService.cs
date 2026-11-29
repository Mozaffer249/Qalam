using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Qalam.Data.AppMetaData;
using Qalam.Data.DTOs.Packages;
using Qalam.Data.Entity.Common.Enums;
using Qalam.Data.Entity.Course;
using Qalam.Data.Entity.Packages;
using Qalam.Data.Helpers;
using Qalam.Infrastructure.context;
using Qalam.Infrastructure.Repositories;
using Qalam.Service.Abstracts;
using Qalam.Service.Models.Pricing;

namespace Qalam.Service.Packages;

public sealed class PackageSubscriptionService(ApplicationDBContext db, PackageCatalogService catalog,
    PackageBookingService booking, IGuardianChildrenService children, IPricingSnapshotWriter snapshots,
    IOptions<EnrollmentSettings> settings)
{
    internal IQueryable<PackageSubscription> Subscriptions => db.PackageSubscriptions
        .Include(x => x.Enrollments).ThenInclude(x => x.Participants)
        .Include(x => x.Enrollments).ThenInclude(x => x.SelectedSessionSlots);

    public async Task<PackageSubscriptionDto> CreateAsync(int payer, CreatePackageSubscriptionDto input, CancellationToken ct)
    {
        var hash = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
        {
            input.PackageId, input.PackageRevision, input.PrimaryStudentId,
            Group = input.GroupStudentIds.Order(),
            Bookings = input.Bookings.OrderBy(x => x.CourseId)
                .Select(x => new { x.CourseId, Slots = x.Slots.OrderBy(y => y.SessionNumber) })
        })));
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await PackageLocks.AcquireAsync(db, $"package-request:{payer}:{input.CheckoutKey}", ct);
        var replay = await Subscriptions.FirstOrDefaultAsync(x => x.PayerUserId == payer && x.CheckoutKey == input.CheckoutKey, ct);
        if (replay != null)
        {
            if (replay.RequestHash != hash)
                throw new PackageException("PackageCheckoutKeyUsed");
            return Describe(replay, DateTime.UtcNow);
        }

        await PackageLocks.AcquireAsync(db, $"package-offer:{input.PackageId}", ct);
        var teacherIds = await db.EducationPackageItems.AsNoTracking().Where(x => x.EducationPackageId == input.PackageId)
            .Select(x => x.Course.TeacherId).Distinct().OrderBy(x => x).ToListAsync(ct);
        foreach (var teacherId in teacherIds)
            await PackageLocks.AcquireAsync(db, $"teacher-booking:{teacherId}", ct);

        var now = DateTime.UtcNow;
        var offer = await catalog.Offers.AsNoTracking().FirstOrDefaultAsync(x => x.Id == input.PackageId, ct)
            ?? throw new PackageException("PackageNotFound");
        var quote = PackageCatalogService.Describe(offer, now);
        if (offer.Revision != input.PackageRevision)
            throw new PackageException("PackageChanged");
        if (!quote.IsAvailable)
            throw new PackageException("PackageUnavailable");

        var primary = await children.ResolveTargetStudentIdAsync(payer, input.PrimaryStudentId, ct)
            ?? throw new PackageException("PackageLearnerForbidden");
        var owned = await children.GetOwnedStudentIdsAsync(payer, ct);
        var roster = input.GroupStudentIds.Append(primary).Distinct().ToArray();
        if (roster.Any(x => !owned.Contains(x)))
            throw new PackageException("PackageLearnerForbidden");
        if ((input.GroupStudentIds.Count > 0 && !quote.Courses.Any(x => x.IsGroup))
            || quote.Courses.Any(x => x.IsGroup && roster.Length > x.MaxStudents))
            throw new PackageException("PackageInvalidGroup");

        var bookings = input.Bookings.ToDictionary(x => x.CourseId);
        if (!bookings.Keys.ToHashSet().SetEquals(quote.Courses.Select(x => x.CourseId)))
            throw new PackageException("PackageInvalidCourses");

        var existing = await Subscriptions.AsNoTracking().Where(x => x.EducationPackageId == offer.Id
            && ((x.Status == PackageSubscriptionStatus.PendingPayment && x.PaymentDeadline > now)
                || (x.Status == PackageSubscriptionStatus.Active && x.StudyEndsAt > now
                    && x.Enrollments.Any(e => e.EnrollmentStatus == EnrollmentStatus.Active)))
            && x.Enrollments.Any(e => e.Participants.Any(p => roster.Contains(p.StudentId)))).AnyAsync(ct);
        if (existing)
            throw new PackageException("PackageDuplicate");

        var subscription = new PackageSubscription
        {
            EducationPackageId = offer.Id,
            PayerUserId = payer,
            PrimaryStudentId = primary,
            CheckoutKey = input.CheckoutKey,
            RequestHash = hash,
            OfferSnapshot = JsonSerializer.Serialize(quote),
            Status = PackageSubscriptionStatus.PendingPayment,
            CreatedBy = payer
        };

        var combined = new List<CourseSchedule>();
        foreach (var item in offer.Items)
        {
            var course = item.Course;
            var selection = bookings[course.Id].Slots;
            combined.AddRange(await booking.ValidateAsync(course, selection, now, now.AddDays(offer.StudyDays), ct));
            var isGroup = PackageCatalogService.IsGroup(course);
            var learners = isGroup ? roster : [primary];
            subscription.Enrollments.Add(new Enrollment
            {
                CourseId = course.Id,
                OwnerUserId = payer,
                ApprovedAt = now,
                ApprovedByTeacherId = course.TeacherId,
                Kind = isGroup ? EnrollmentKind.Group : EnrollmentKind.Individual,
                LeaderStudentId = isGroup ? primary : null,
                PreferredStartDate = selection.Min(x => x.Date),
                PreferredEndDate = PlatformTime.ToPlatformDate(now.AddDays(offer.StudyDays)),
                Participants = learners.Select(x => new EnrollmentParticipant { StudentId = x, PaymentStatus = PaymentStatus.Pending }).ToList(),
                SelectedSessionSlots = selection.Select(x => new EnrollmentSelectedSessionSlot
                {
                    SessionNumber = x.SessionNumber, TeacherAvailabilityId = x.TeacherAvailabilityId, SessionDate = x.Date
                }).ToList()
            });
        }
        PackageBookingService.ValidateCombined(combined);
        subscription.PaymentDeadline = new[] { offer.SaleEndsAt, now.AddHours(settings.Value.PaymentDeadlineHours),
            combined.Min(PackageBookingService.StartsAt) }.Min();
        foreach (var enrollment in subscription.Enrollments)
            enrollment.PaymentDeadline = subscription.PaymentDeadline;

        db.PackageSubscriptions.Add(subscription);
        await db.SaveChangesAsync(ct);
        var weights = new Dictionary<int, decimal>();
        var pricing = new Dictionary<int, Qalam.Data.Entity.Pricing.PricingSnapshot>();
        foreach (var item in offer.Items)
        {
            var enrollment = subscription.Enrollments.Single(x => x.CourseId == item.CourseId);
            var snapshot = await snapshots.CreateAndSaveAsync(new()
            {
                Context = PricingSnapshotContext.Enrollment,
                ContextEntityId = enrollment.Id,
                DomainId = item.Course.DomainId,
                SessionTypeCode = item.Course.SessionType.Code,
                MarketCode = PricingMarketDefaults.DefaultMarketCode,
                TotalMinutes = item.Course.Sessions.Sum(x => x.DurationMinutes),
                TeacherId = item.Course.TeacherId,
                AsOf = now
            }, ct);
            weights.Add(item.SubjectId, Math.Max(0m, snapshot.TotalPrice));
            pricing.Add(item.SubjectId, snapshot);
            enrollment.PricingSnapshotId = snapshot.Id;
        }
        var allocations = PackageRules.Allocate(quote.Price.FinalPrice, weights);
        foreach (var item in offer.Items)
        {
            var enrollment = subscription.Enrollments.Single(x => x.CourseId == item.CourseId);
            var snapshot = pricing[item.SubjectId];
            enrollment.AmountDue = allocations[item.SubjectId];
            snapshot.TotalPrice = enrollment.AmountDue;
            snapshot.PlatformShare = snapshot.TotalPrice - snapshot.TeacherEarnings;
        }
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Describe(subscription, now);
    }

    public async Task<List<PackageSubscriptionDto>> ListAsync(int payer, CancellationToken ct)
    {
        var rows = await Subscriptions.AsNoTracking().Where(x => x.PayerUserId == payer)
            .OrderByDescending(x => x.Id).ToListAsync(ct);
        var now = DateTime.UtcNow;
        return rows.Select(x => Describe(x, now)).ToList();
    }

    public async Task<PackageSubscriptionDto> GetAsync(int id, int payer, CancellationToken ct)
        => Describe(await LoadAsync(id, payer, ct), DateTime.UtcNow);

    internal async Task<PackageSubscription> LoadAsync(int id, int? payer, CancellationToken ct)
        => await Subscriptions.FirstOrDefaultAsync(x => x.Id == id && (!payer.HasValue || x.PayerUserId == payer), ct)
            ?? throw new PackageException("PackageSubscriptionNotFound");

    public async Task<PackageSubscriptionDto> CancelAsync(int id, int payer, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await PackageLocks.AcquireAsync(db, $"package-subscription:{id}", ct);
        var subscription = await LoadAsync(id, payer, ct);
        var state = Status(subscription, DateTime.UtcNow);
        if (subscription.Status == PackageSubscriptionStatus.PendingPayment)
            EndPending(subscription, state == PackageSubscriptionStatus.Expired ? state : PackageSubscriptionStatus.Cancelled, payer);
        else if (state is not PackageSubscriptionStatus.Cancelled and not PackageSubscriptionStatus.Expired)
            throw new PackageException("PackageNotPayable");
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Describe(subscription, DateTime.UtcNow);
    }

    public async Task ExpireAsync(CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var expired = await db.PackageSubscriptions.AsNoTracking()
            .Where(x => x.Status == PackageSubscriptionStatus.PendingPayment && x.PaymentDeadline <= now)
            .Select(x => x.Id).ToListAsync(ct);
        foreach (var id in expired)
        {
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            await PackageLocks.AcquireAsync(db, $"package-subscription:{id}", ct);
            var row = await LoadAsync(id, null, ct);
            if (row.Status == PackageSubscriptionStatus.PendingPayment)
            {
                EndPending(row, PackageSubscriptionStatus.Expired, null);
                await db.SaveChangesAsync(ct);
            }
            await transaction.CommitAsync(ct);
        }
    }

    internal static void EndPending(PackageSubscription row, PackageSubscriptionStatus state, int? cancelledBy)
    {
        row.Status = state;
        row.UpdatedAt = DateTime.UtcNow;
        foreach (var enrollment in row.Enrollments.Where(x => x.EnrollmentStatus == EnrollmentStatus.PendingPayment))
        {
            enrollment.EnrollmentStatus = EnrollmentStatus.Cancelled;
            enrollment.CancelledAt = row.UpdatedAt;
            enrollment.CancelledByUserId = cancelledBy;
            foreach (var participant in enrollment.Participants)
                participant.PaymentStatus = PaymentStatus.Cancelled;
        }
    }

    internal static PackageDto ReadOffer(PackageSubscription row)
        => JsonSerializer.Deserialize<PackageDto>(row.OfferSnapshot)!;

    /// <summary>
    /// Returns the frozen final price (SAR) for a pending-payment subscription owned by
    /// <paramref name="payerUserId"/>. Used by Apple IAP intent to size the tier SKU.
    /// </summary>
    public async Task<decimal> GetPendingFinalPriceSarAsync(int subscriptionId, int payerUserId, CancellationToken ct)
    {
        var subscription = await LoadAsync(subscriptionId, payerUserId, ct);
        if (subscription.Status != PackageSubscriptionStatus.PendingPayment)
            throw new PackageException("PackageNotPayable");
        return ReadOffer(subscription).Price.FinalPrice;
    }

    internal static PackageSubscriptionStatus Status(PackageSubscription row, DateTime now)
    {
        if (row.Status == PackageSubscriptionStatus.PendingPayment && row.PaymentDeadline <= now)
            return PackageSubscriptionStatus.Expired;
        if (row.Status != PackageSubscriptionStatus.Active)
            return row.Status;
        if (row.Enrollments.All(x => x.EnrollmentStatus == EnrollmentStatus.Cancelled))
            return PackageSubscriptionStatus.Cancelled;
        if (row.Enrollments.All(x => x.EnrollmentStatus is EnrollmentStatus.Completed or EnrollmentStatus.Cancelled))
            return PackageSubscriptionStatus.Completed;
        return row.StudyEndsAt <= now ? PackageSubscriptionStatus.Expired : PackageSubscriptionStatus.Active;
    }

    private static PackageSubscriptionDto Describe(PackageSubscription row, DateTime now)
        => new(row.Id, ReadOffer(row), row.PrimaryStudentId, Status(row, now),
            DateTime.SpecifyKind(row.PaymentDeadline, DateTimeKind.Utc),
            Utc(row.ActivatedAt), Utc(row.StudyEndsAt), row.ActivatedPaymentId,
            row.Enrollments.OrderBy(x => x.CourseId).Select(x => new PackageEnrollmentDto(x.Id, x.CourseId!.Value,
                x.AmountDue, x.EnrollmentStatus)).ToArray());

    private static DateTime? Utc(DateTime? value) => value.HasValue ? DateTime.SpecifyKind(value.Value, DateTimeKind.Utc) : null;
}
