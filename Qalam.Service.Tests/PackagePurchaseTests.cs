using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Qalam.Data.DTOs.Packages;
using Qalam.Data.Entity.Common;
using Qalam.Data.Entity.Common.Enums;
using Qalam.Data.Entity.Course;
using Qalam.Data.Entity.Education;
using Qalam.Data.Entity.Packages;
using Qalam.Data.Entity.Pricing;
using Qalam.Data.Entity.Teacher;
using Qalam.Data.Entity.Teaching;
using Qalam.Data.Helpers;
using Qalam.Infrastructure.Abstracts;
using Qalam.Infrastructure.context;
using Qalam.Service.Abstracts;
using Qalam.Service.Implementations;
using Qalam.Service.Models.Pricing;
using Qalam.Service.Packages;

namespace Qalam.Service.Tests;

public class PackagePurchaseTests
{
    [Theory]
    [InlineData(100, 15, 85)]
    [InlineData(100, 20, 80)]
    [InlineData(100, 10, 90)]
    [InlineData(100, 100, 0)]
    [InlineData(1.01, 50, 0.51)]
    public void ServerPriceRoundsOnce(decimal original, decimal percentage, decimal expected)
    {
        var quote = PackageRules.Price(original, percentage);
        Assert.Equal(expected, quote.FinalPrice);
        Assert.Equal(original - expected, quote.DiscountAmount);
        Assert.Equal("SAR", quote.Currency);
    }

    [Fact]
    public void AllocationsAddUpAndBreakTiesBySubject()
    {
        var shares = PackageRules.Allocate(1m, new Dictionary<int, decimal> { [12] = 21, [9] = 21, [17] = 21 });
        Assert.Equal(0.34m, shares[9]);
        Assert.Equal(0.33m, shares[12]);
        Assert.Equal(1m, shares.Values.Sum());
    }

    [Theory]
    [InlineData(1, 15)]
    [InlineData(2, 20)]
    [InlineData(3, 10)]
    public async Task QuoteCreatesOnlyAssignedEnrollments(int count, decimal percentage)
    {
        await using var fixture = await Fixture.CreateAsync(count, percentage);
        var row = await fixture.Subscriptions.CreateAsync(Fixture.Payer, fixture.Input, default);
        var expected = PackageRules.Price(100m, percentage);
        Assert.Equal(expected, row.Package.Price);
        Assert.Equal(count, row.Enrollments.Count);
        Assert.Equal(expected.FinalPrice, row.Enrollments.Sum(x => x.Amount));
        Assert.All(row.Enrollments, x => Assert.Equal(EnrollmentStatus.PendingPayment, x.Status));
        Assert.Empty(fixture.Db.CourseSchedules);
        Assert.Equal(fixture.Input.Bookings.Select(x => x.CourseId).Order(),
            row.Enrollments.Select(x => x.CourseId).Order());
        Assert.Equal(count == 3 ? 2 : 1, row.Package.Courses.Select(x => x.DomainCode).Distinct().Count());

        var sameRequest = await fixture.Subscriptions.CreateAsync(Fixture.Payer, fixture.Input, default);
        Assert.Equal(row.Id, sameRequest.Id);
        fixture.Input.CheckoutKey = Guid.NewGuid();
        await ExpectAsync("PackageDuplicate", () => fixture.Subscriptions.CreateAsync(Fixture.Payer, fixture.Input, default));
        await ExpectAsync("PackageSubscriptionNotFound", () => fixture.Subscriptions.GetAsync(row.Id, 999, default));
    }

    [Fact]
    public async Task RejectsWrongSubjectCourseForeignLearnerStaleRevisionAndOverlappingSlots()
    {
        await using var fixture = await Fixture.CreateAsync(3, 10);
        var input = fixture.Input;
        var first = input.Bookings[0];
        input.Bookings[0] = first with { CourseId = 999 };
        await ExpectAsync("PackageInvalidCourses", () => fixture.Subscriptions.CreateAsync(Fixture.Payer, input, default));
        input.Bookings[0] = first;
        input.GroupStudentIds = [999];
        await ExpectAsync("PackageLearnerForbidden", () => fixture.Subscriptions.CreateAsync(Fixture.Payer, input, default));
        input.GroupStudentIds = [2];
        input.PackageRevision++;
        await ExpectAsync("PackageChanged", () => fixture.Subscriptions.CreateAsync(Fixture.Payer, input, default));
        input.PackageRevision--;
        var second = input.Bookings[1];
        input.Bookings[1] = second with { Slots = [second.Slots[0] with { Date = first.Slots[0].Date }] };
        var slot = await fixture.Db.TeacherAvailabilities.FindAsync(second.Slots[0].TeacherAvailabilityId);
        slot!.DayOfWeekId = (int)first.Slots[0].Date.DayOfWeek + 1;
        await fixture.Db.SaveChangesAsync();
        await ExpectAsync("PackageInvalidSlots", () => fixture.Subscriptions.CreateAsync(Fixture.Payer, input, default));
        Assert.Empty(fixture.Db.Enrollments);
    }

    [Fact]
    public async Task FreePackageActivatesOnlyAssignedCoursesForTheOwnedRoster()
    {
        await using var fixture = await Fixture.CreateAsync(3, 100);
        var subscription = await fixture.Subscriptions.CreateAsync(Fixture.Payer, fixture.Input, default);
        var payment = await fixture.Settlement.PayAsync(subscription.Id, Fixture.Payer, "free", default);
        Assert.True(payment.EnrollmentActivated);
        Assert.Equal(0, payment.TotalAmount);
        Assert.Equal(3, payment.SchedulesCreated);
        Assert.Empty(fixture.Db.Payments);
        var enrollments = await fixture.Db.Enrollments.Include(x => x.Participants).Include(x => x.PricingSnapshot)
            .OrderBy(x => x.CourseId).ToListAsync();
        Assert.All(enrollments, x =>
        {
            Assert.Equal(EnrollmentStatus.Active, x.EnrollmentStatus);
            Assert.False(x.IsFreeTrial);
            Assert.Equal(40m, x.PricingSnapshot!.TeacherEarnings);
        });
        Assert.Equal([1], enrollments[0].Participants.Select(x => x.StudentId).ToArray());
        Assert.Equal([1, 2], enrollments[2].Participants.Select(x => x.StudentId).Order().ToArray());
        var repeat = await fixture.Settlement.PayAsync(subscription.Id, Fixture.Payer, "free", default);
        Assert.True(repeat.EnrollmentActivated);
        Assert.Equal(3, await fixture.Db.CourseSchedules.CountAsync());
    }

    [Fact]
    public async Task LosingTheLastCourseSlotReversesTheEntireCharge()
    {
        await using var fixture = await Fixture.CreateAsync(2, 20);
        var subscription = await fixture.Subscriptions.CreateAsync(Fixture.Payer, fixture.Input, default);
        var lastSlot = fixture.Input.Bookings.Last().Slots.Single();
        fixture.Db.CourseSchedules.Add(new CourseSchedule
        {
            Date = lastSlot.Date, TeacherAvailabilityId = lastSlot.TeacherAvailabilityId,
            DurationMinutes = 60, Status = ScheduleStatus.Scheduled
        });
        var payment = new Qalam.Data.Entity.Payment.Payment
        {
            PayerUserId = Fixture.Payer, TotalAmount = 80m, PaymentProvider = "Moyasar", Status = PaymentStatus.Succeeded
        };
        fixture.Db.Payments.Add(payment);
        await fixture.Db.SaveChangesAsync();

        var outcome = await fixture.Settlement.ConfirmAsync(payment, subscription.Id, default);

        Assert.Equal("PackagePaymentReversed", outcome.ErrorCode);
        Assert.Single(fixture.Db.CourseSchedules);
        Assert.Empty(fixture.Db.EnrollmentPayments);
        Assert.All(fixture.Db.Enrollments, enrollment => Assert.Equal(EnrollmentStatus.Cancelled, enrollment.EnrollmentStatus));
    }

    [Fact]
    public async Task OfferEditsAndDeletionPreserveExistingCheckouts()
    {
        await using var fixture = await Fixture.CreateAsync(2, 20);
        var first = await fixture.Subscriptions.CreateAsync(Fixture.Payer, fixture.Input, default);
        var offer = first.Package;
        var edited = await fixture.Catalog.SaveAsync(offer.Id, new SavePackageDto
        {
            Revision = offer.Revision, NameAr = "نسخة جديدة", NameEn = "New offer",
            OriginalPrice = 200m, DiscountPercent = 10m, StudyDays = offer.StudyDays,
            SaleStartsAt = offer.SaleStartsAt, SaleEndsAt = offer.SaleEndsAt,
            Courses = offer.Courses.Select(x => new PackageItemInput(x.SubjectId, x.CourseId)).ToList()
        }, Fixture.Payer, default);
        Assert.Equal(180m, edited.Price.FinalPrice);
        await fixture.Catalog.ChangeStatusAsync(edited.Id, edited.Revision, false, true, Fixture.Payer, default);
        await ExpectAsync("PackageNotFound", () => fixture.Catalog.GetAsync(offer.Id, false, default));
        var quote = await fixture.Subscriptions.GetAsync(first.Id, Fixture.Payer, default);
        Assert.Equal(first.Package.Price, quote.Package.Price);
        Assert.Equal(offer.Courses.Count, quote.Package.Courses.Count);
    }

    [Fact]
    public async Task LateCaptureReversesOnceAndCreatesNoSchedules()
    {
        await using var fixture = await Fixture.CreateAsync(1, 15);
        var subscription = await fixture.Subscriptions.CreateAsync(Fixture.Payer, fixture.Input, default);
        var payment = new Qalam.Data.Entity.Payment.Payment
        {
            PayerUserId = Fixture.Payer, TotalAmount = 85m, Currency = "SAR", PaymentProvider = "Moyasar",
            Status = PaymentStatus.Succeeded
        };
        fixture.Db.Payments.Add(payment);
        var row = await fixture.Db.PackageSubscriptions.FindAsync(subscription.Id);
        row!.PaymentDeadline = DateTime.UtcNow.AddSeconds(-1);
        await fixture.Db.SaveChangesAsync();

        var confirmed = await fixture.Settlement.ConfirmAsync(payment, subscription.Id, default);
        Assert.Equal("PackagePaymentReversed", confirmed.ErrorCode);
        var replay = await fixture.Settlement.ConfirmAsync(payment, subscription.Id, default);
        Assert.Equal("PackagePaymentReversed", replay.ErrorCode);
        fixture.Wallet.Verify(x => x.CreditAsync(It.Is<WalletEntryRequest>(r => r.Amount == 85m
            && r.Type == WalletTransactionType.Reversal && r.PaymentId == payment.Id), It.IsAny<CancellationToken>()), Times.Once);
        Assert.Equal(PaymentStatus.Refunded, payment.Status);
        Assert.Equal(PackageSubscriptionStatus.Expired, row.Status);
        Assert.Empty(fixture.Db.CourseSchedules);
    }

    private static async Task ExpectAsync(string code, Func<Task> action)
        => Assert.Equal(code, (await Assert.ThrowsAsync<PackageException>(action)).Code);

    private sealed class Fixture : IAsyncDisposable
    {
        internal const int Payer = 12;
        internal ApplicationDBContext Db { get; }
        internal PackageSubscriptionService Subscriptions { get; }
        internal PackageCatalogService Catalog { get; }
        internal PackageSettlementService Settlement { get; }
        internal CreatePackageSubscriptionDto Input { get; }
        internal Mock<IStudentWalletService> Wallet { get; } = new();

        private Fixture(ApplicationDBContext db, CreatePackageSubscriptionDto input)
        {
            Db = db;
            Input = input;
            var children = new Mock<IGuardianChildrenService>();
            children.Setup(x => x.ResolveTargetStudentIdAsync(Payer, 1, It.IsAny<CancellationToken>())).ReturnsAsync(1);
            children.Setup(x => x.GetOwnedStudentIdsAsync(Payer, It.IsAny<CancellationToken>())).ReturnsAsync(new HashSet<int> { 1, 2 });
            var availability = new Mock<ITeacherAvailabilityRepository>();
            availability.Setup(x => x.GetTeacherExceptionsAsync(It.IsAny<int>(), It.IsAny<DateOnly?>(), It.IsAny<DateOnly?>()))
                .ReturnsAsync(new List<TeacherAvailabilityException>());
            var snapshots = new Mock<IPricingSnapshotWriter>();
            snapshots.Setup(x => x.CreateAndSaveAsync(It.IsAny<CreatePricingSnapshotRequest>(), It.IsAny<CancellationToken>()))
                .Returns(async (CreatePricingSnapshotRequest quote, CancellationToken ct) =>
                {
                    var snapshot = new PricingSnapshot
                    {
                        Context = quote.Context, ContextEntityId = quote.ContextEntityId, DomainId = quote.DomainId,
                        TeacherId = quote.TeacherId, MarketCode = "sa", Currency = "SAR",
                        SessionTypeCode = quote.SessionTypeCode, TotalMinutes = quote.TotalMinutes,
                        TotalPrice = 60m, TeacherEarnings = 40m
                    };
                    db.PricingSnapshots.Add(snapshot);
                    await db.SaveChangesAsync(ct);
                    return snapshot;
                });
            Wallet.Setup(x => x.CreditAsync(It.IsAny<WalletEntryRequest>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(WalletOperationResult.Ok(new Qalam.Data.Entity.Payment.WalletTransaction()));
            Catalog = new PackageCatalogService(db, Mock.Of<IAuditService>());
            var booking = new PackageBookingService(db, availability.Object, new ScheduleGenerationService());
            Subscriptions = new PackageSubscriptionService(db, Catalog, booking, children.Object, snapshots.Object,
                Options.Create(new EnrollmentSettings { PaymentDeadlineHours = 2 }));
            Settlement = new PackageSettlementService(db, Subscriptions, Catalog, booking, Wallet.Object,
                Mock.Of<IPaymentGatewayResolver>(), Mock.Of<IPolicyResolver>(), Mock.Of<ILrsDispatchService>(),
                children.Object, NullLogger<PackageSettlementService>.Instance);
        }

        internal static async Task<Fixture> CreateAsync(int count, decimal percentage)
        {
            var options = new DbContextOptionsBuilder<ApplicationDBContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .ConfigureWarnings(x => x.Ignore(InMemoryEventId.TransactionIgnoredWarning)).Options;
            var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
                { ["EncryptionSettings:Key"] = "0123456789abcdef0123456789abcdef" }).Build();
            var db = new ApplicationDBContext(options, config);
            var school = new EducationDomain { Code = "school", NameAr = "مدرسة", NameEn = "School" };
            var skills = new EducationDomain { Code = "skills", NameAr = "مهارات", NameEn = "Skills" };
            var individual = new SessionType { Code = "individual", NameAr = "فردي", NameEn = "Individual" };
            var group = new SessionType { Code = "group", NameAr = "جماعي", NameEn = "Group" };
            var now = DateTime.UtcNow;
            var offer = new EducationPackage
            {
                NameAr = "باقة", NameEn = "Bundle", OriginalPrice = 100m, DiscountPercent = percentage,
                IsActive = true, AllowsGroup = true, StudyDays = 14,
                SaleStartsAt = now.AddDays(-1), SaleEndsAt = now.AddDays(2)
            };
            var input = new CreatePackageSubscriptionDto
            {
                PrimaryStudentId = 1, PackageRevision = 1, CheckoutKey = Guid.NewGuid(),
                GroupStudentIds = count == 3 ? [2] : []
            };
            for (var i = 0; i < count; i++)
            {
                var teacherId = 20 + i;
                var subject = new Subject { NameAr = "مادة", NameEn = $"Subject {i}", Domain = i == 2 ? skills : school };
                var course = new Course
                {
                    Title = $"Course {i}", TeacherId = teacherId, TeachingModeId = 1,
                    IsActive = true, CanIncludeInPackages = true, Status = CourseStatus.Published,
                    TeacherSubject = new TeacherSubject { Subject = subject, TeacherId = teacherId },
                    SessionType = i == 2 ? group : individual, MaxStudents = i == 2 ? 3 : null,
                    Sessions = [new CourseSession { SessionNumber = 1, DurationMinutes = 60 }]
                };
                var date = PlatformTime.ToPlatformDate(now).AddDays(1 + i);
                var slot = new TeacherAvailability
                {
                    TeacherId = teacherId, DayOfWeekId = (int)date.DayOfWeek + 1,
                    TimeSlot = new TimeSlot { StartTime = TimeSpan.FromHours(14), EndTime = TimeSpan.FromHours(15) }
                };
                db.TeacherAvailabilities.Add(slot);
                offer.Items.Add(new EducationPackageItem { Subject = subject, Course = course });
                input.Bookings.Add(new PackageBookingInput(course.Id, [new PackageSlotInput(1, slot.Id, date)]));
            }
            db.EducationPackages.Add(offer);
            await db.SaveChangesAsync();
            input.PackageId = offer.Id;
            for (var i = 0; i < count; i++)
                input.Bookings[i] = input.Bookings[i] with { CourseId = offer.Items.ElementAt(i).CourseId };
            db.ChangeTracker.Clear();
            return new Fixture(db, input);
        }

        public ValueTask DisposeAsync() => Db.DisposeAsync();
    }
}
