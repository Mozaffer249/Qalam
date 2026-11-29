using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Qalam.Data.DTOs.Packages;
using Qalam.Data.DTOs.Payment;
using Qalam.Data.Entity.Common.Enums;
using Qalam.Data.Entity.Course;
using Qalam.Data.Entity.Packages;
using Qalam.Data.Entity.Payment;
using Qalam.Data.Helpers;
using Qalam.Infrastructure.context;
using Qalam.Infrastructure.Repositories;
using Qalam.Service.Abstracts;
using Qalam.Service.Implementations;

namespace Qalam.Service.Packages;

public sealed class PackageSettlementService(ApplicationDBContext db, PackageSubscriptionService subscriptions,
    PackageCatalogService catalog, PackageBookingService booking, IStudentWalletService wallet,
    IPaymentGatewayResolver gateways, IPolicyResolver policy, ILrsDispatchService lrs,
    IGuardianChildrenService children, ILogger<PackageSettlementService> logger)
{
    public async Task<PaymentResultDto> PayAsync(int id, int payer, string method, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await PackageLocks.AcquireAsync(db, $"package-subscription:{id}", ct);
        var subscription = await subscriptions.LoadAsync(id, payer, ct);
        if (subscription.ActivatedAt.HasValue)
            return Result(subscription, null, 0);

        var offer = PackageSubscriptionService.ReadOffer(subscription);
        await LockTeachersAsync(offer, ct);
        var now = DateTime.UtcNow;
        if (PackageSubscriptionService.Status(subscription, now) != PackageSubscriptionStatus.PendingPayment)
            throw new PackageException("PackageNotPayable");
        var schedules = await PlanAsync(subscription, offer, now, ct);
        Payment? payment = null;
        if (offer.Price.FinalPrice > 0)
        {
            string provider;
            if (method == "wallet")
                provider = WalletSettings.ProviderName;
            else if (method == "mock" && await IsMockAsync(ct))
                provider = MockPaymentGateway.Name;
            else
                throw new PackageException("PackageInvalidPaymentMethod");

            payment = CreatePayment(subscription, offer, provider);
            db.Payments.Add(payment);
            await db.SaveChangesAsync(ct);
            if (method == "wallet")
            {
                var debit = await wallet.DebitAsync(new()
                {
                    UserId = payer, PaymentId = payment.Id, Amount = payment.TotalAmount,
                    Type = WalletTransactionType.Payment, Description = offer.NameEn, ReasonCode = "PACKAGE_PAYMENT"
                }, ct);
                if (!debit.Succeeded)
                    throw new PackageException("PackageWalletInsufficient");
            }
            payment.Status = PaymentStatus.Succeeded;
        }

        await ActivateAsync(subscription, schedules, payment, now, ct);
        await tx.CommitAsync(ct);
        await DispatchAsync(subscription, ct);
        return Result(subscription, payment, schedules.Values.Sum(x => x.Count));
    }

    public async Task<PaymentConfirmationOutcome> ConfirmAsync(Payment payment, int id, CancellationToken ct,
        Action<Payment>? applyVerifiedPayment = null)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await PackageLocks.AcquireAsync(db, $"package-subscription:{id}", ct);
        await db.Entry(payment).ReloadAsync(ct);
        var subscription = await subscriptions.LoadAsync(id, null, ct);
        if (subscription.ActivatedPaymentId == payment.Id)
            return PaymentConfirmationOutcome.Ok(Result(subscription, payment, 0));
        if (payment.Status == PaymentStatus.Refunded)
            return PaymentConfirmationOutcome.Fail("PackagePaymentReversed", "The amount was returned to the wallet.");
        applyVerifiedPayment?.Invoke(payment);
        if (payment.Status != PaymentStatus.Succeeded)
            return PaymentConfirmationOutcome.Fail("PackageNotPayable", "Payment cannot be settled.");

        var offer = PackageSubscriptionService.ReadOffer(subscription);
        if (payment.PayerUserId != subscription.PayerUserId || payment.Currency != offer.Price.Currency
            || payment.TotalAmount != offer.Price.FinalPrice)
            return PaymentConfirmationOutcome.Fail("PackagePaymentMismatch", "Payment does not match the package quote.");

        if (PackageSubscriptionService.Status(subscription, DateTime.UtcNow) == PackageSubscriptionStatus.PendingPayment)
            await LockTeachersAsync(offer, ct);
        var now = DateTime.UtcNow;
        var status = PackageSubscriptionService.Status(subscription, now);
        Dictionary<int, List<CourseSchedule>>? schedules = null;
        if (status == PackageSubscriptionStatus.PendingPayment)
        {
            try
            {
                schedules = await PlanAsync(subscription, offer, now, ct);
            }
            catch (PackageException)
            {
                PackageSubscriptionService.EndPending(subscription, PackageSubscriptionStatus.Cancelled, null);
            }
        }
        else if (subscription.Status == PackageSubscriptionStatus.PendingPayment)
        {
            PackageSubscriptionService.EndPending(subscription, PackageSubscriptionStatus.Expired, null);
        }

        if (schedules == null)
        {
            var reversal = await wallet.CreditAsync(new()
            {
                UserId = subscription.PayerUserId, PaymentId = payment.Id, Amount = payment.TotalAmount,
                Type = WalletTransactionType.Reversal, Description = offer.NameEn, ReasonCode = "PACKAGE_UNFULFILLED"
            }, ct);
            if (!reversal.Succeeded)
                throw new InvalidOperationException("Package payment reversal could not be applied.");
            payment.Status = PaymentStatus.Refunded;
            payment.FailureMessage = "PACKAGE_UNFULFILLED";
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return PaymentConfirmationOutcome.Fail("PackagePaymentReversed", "The amount was returned to the wallet.");
        }

        await ActivateAsync(subscription, schedules, payment, now, ct);
        await tx.CommitAsync(ct);
        await DispatchAsync(subscription, ct);
        return PaymentConfirmationOutcome.Ok(Result(subscription, payment, schedules.Values.Sum(x => x.Count)));
    }

    private async Task<bool> IsMockAsync(CancellationToken ct)
    {
        try
        {
            return string.Equals((await gateways.ResolveActiveAsync(ct)).ProviderName, MockPaymentGateway.Name, StringComparison.OrdinalIgnoreCase);
        }
        catch (InvalidOperationException)
        {
            throw new PackageException("PackagePaymentUnavailable");
        }
    }

    internal static Payment CreatePayment(PackageSubscription subscription, PackageDto offer, string provider)
        => new()
        {
            PayerUserId = subscription.PayerUserId,
            Currency = offer.Price.Currency,
            PaymentProvider = provider,
            ProviderTransactionId = Guid.NewGuid().ToString(),
            Subtotal = offer.Price.OriginalPrice,
            DiscountAmount = offer.Price.DiscountAmount,
            TotalAmount = offer.Price.FinalPrice,
            PaymentItems = [new PaymentItem
            {
                ItemType = PaymentItemType.PackageSubscription, ReferenceId = subscription.Id,
                Amount = offer.Price.FinalPrice, Description = offer.NameEn
            }]
        };

    private async Task LockTeachersAsync(PackageDto offer, CancellationToken ct)
    {
        foreach (var teacherId in offer.Courses.Select(x => x.TeacherId).Distinct().Order())
            await PackageLocks.AcquireAsync(db, $"teacher-booking:{teacherId}", ct);
    }

    private async Task<Dictionary<int, List<CourseSchedule>>> PlanAsync(
        PackageSubscription subscription, PackageDto offer, DateTime now, CancellationToken ct)
    {
        var owned = await children.GetOwnedStudentIdsAsync(subscription.PayerUserId, ct);
        if (subscription.Enrollments.Any(x => x.Participants.Any(p => !owned.Contains(p.StudentId))))
            throw new PackageException("PackageLearnerForbidden");
        var courseIds = offer.Courses.Select(x => x.CourseId).ToArray();
        var courses = await catalog.Courses.AsNoTracking().Where(x => courseIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        var planned = new Dictionary<int, List<CourseSchedule>>();
        foreach (var item in offer.Courses)
        {
            var enrollment = subscription.Enrollments.Single(x => x.CourseId == item.CourseId);
            if (!courses.TryGetValue(item.CourseId, out var course)
                || !PackageCatalogService.IsEligible(course, item.SubjectId, offer.AllowsGroup)
                || course.TeacherId != item.TeacherId || PackageCatalogService.IsGroup(course) != item.IsGroup
                || !course.Sessions.OrderBy(x => x.SessionNumber)
                    .Select(x => new PackageSessionDto(x.SessionNumber, x.DurationMinutes)).SequenceEqual(item.Sessions)
                || (item.IsGroup && enrollment.Participants.Count > course.MaxStudents))
                throw new PackageException("PackageCourseIneligible");

            var slots = enrollment.SelectedSessionSlots
                .Select(x => new PackageSlotInput(x.SessionNumber, x.TeacherAvailabilityId, x.SessionDate)).ToArray();
            planned.Add(enrollment.Id, await booking.ValidateAsync(course, slots, now, now.AddDays(offer.StudyDays), ct));
        }
        PackageBookingService.ValidateCombined(planned.Values.SelectMany(x => x));
        return planned;
    }

    private async Task ActivateAsync(PackageSubscription subscription, Dictionary<int, List<CourseSchedule>> schedules,
        Payment? payment, DateTime now, CancellationToken ct)
    {
        subscription.ActivatedAt = now;
        subscription.StudyEndsAt = now.AddDays(PackageSubscriptionService.ReadOffer(subscription).StudyDays);
        subscription.ActivatedPaymentId = payment?.Id;
        subscription.Status = PackageSubscriptionStatus.Active;
        foreach (var enrollment in subscription.Enrollments)
        {
            enrollment.ActivatedAt = now;
            enrollment.EnrollmentStatus = EnrollmentStatus.Active;
            enrollment.PaidByUserId = subscription.PayerUserId;
            enrollment.PreferredEndDate = PlatformTime.ToPlatformDate(subscription.StudyEndsAt.Value);
            await policy.SnapshotAsync(enrollment, ct);
            foreach (var participant in enrollment.Participants)
            {
                participant.PaidAt = now;
                participant.PaymentStatus = PaymentStatus.Succeeded;
                if (payment != null)
                {
                    payment.EnrollmentPayments.Add(new EnrollmentPayment
                    {
                        EnrollmentParticipantId = participant.Id, Status = PaymentStatus.Succeeded
                    });
                }
            }
            foreach (var schedule in schedules[enrollment.Id])
            {
                schedule.TeacherAvailability = null!;
                enrollment.CourseSchedules.Add(schedule);
            }
        }
        await db.SaveChangesAsync(ct);
    }

    private async Task DispatchAsync(PackageSubscription subscription, CancellationToken ct)
    {
        foreach (var enrollment in subscription.Enrollments)
        {
            try
            {
                await lrs.DispatchEnrollmentActivatedAsync(enrollment, ct);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "LRS dispatch failed for package enrollment {EnrollmentId}", enrollment.Id);
            }
        }
    }

    private static PaymentResultDto Result(PackageSubscription row, Payment? payment, int schedules)
        => new()
        {
            PackageSubscriptionId = row.Id, PaymentId = row.ActivatedPaymentId ?? 0,
            PaidAt = row.ActivatedAt ?? DateTime.UtcNow, Status = payment?.Status ?? PaymentStatus.Succeeded,
            TotalAmount = PackageSubscriptionService.ReadOffer(row).Price.FinalPrice,
            EnrollmentActivated = row.ActivatedAt.HasValue, SchedulesCreated = schedules
        };
}
