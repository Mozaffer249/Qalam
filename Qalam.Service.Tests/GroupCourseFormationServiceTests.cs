using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Qalam.Data.Entity.Common.Enums;
using Qalam.Data.Entity.Course;
using Qalam.Infrastructure.context;
using Qalam.Service.Abstracts;
using Qalam.Service.Implementations;
using Qalam.Data.Entity.Payment;
using Xunit;

namespace Qalam.Service.Tests;

public class GroupCourseFormationServiceTests
{
    private static ApplicationDBContext CreateDb()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["EncryptionSettings:Key"] = "0123456789abcdef0123456789abcdef",
            })
            .Build();

        var options = new DbContextOptionsBuilder<ApplicationDBContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        return new ApplicationDBContext(options, config);
    }

    private static (GroupCourseFormationService Sut, Mock<IRefundService> Refunds) CreateSut(ApplicationDBContext db)
    {
        var dispatcher = new Mock<INotificationDispatcher>();
        var copy = new Mock<INotificationCopyFactory>();
        copy.Setup(c => c.EnrollmentApproved(It.IsAny<int>(), It.IsAny<string?>()))
            .Returns(new NotificationContent("x", "a", "e", "a", "e"));
        copy.Setup(c => c.EnrollmentCancelled(It.IsAny<int>(), It.IsAny<string?>(), It.IsAny<string?>()))
            .Returns(new NotificationContent("x", "a", "e", "a", "e"));
        var refunds = new Mock<IRefundService>();
        refunds.Setup(r => r.RefundEnrollmentPaymentsAsync(
                It.IsAny<int>(), It.IsAny<string>(), It.IsAny<int?>(), It.IsAny<CancellationToken>(), It.IsAny<RefundDestination>()))
            .ReturnsAsync(Array.Empty<Refund>());

        var sut = new GroupCourseFormationService(
            db, dispatcher.Object, copy.Object, refunds.Object,
            NullLogger<GroupCourseFormationService>.Instance);
        return (sut, refunds);
    }

    private static Course SeedCourse(ApplicationDBContext db, int minStudents, DateTime? deadline)
    {
        var course = new Course
        {
            Title = "Open Group",
            TeacherId = 1,
            TeacherSubjectId = 1,
            TeachingModeId = 1,
            SessionTypeId = 1,
            IsOpenGroup = true,
            MinStudents = minStudents,
            MaxStudents = 10,
            RegistrationDeadline = deadline,
            GroupFormationStatus = GroupFormationStatus.Forming,
            Status = CourseStatus.Published,
            CreatedAt = DateTime.UtcNow,
            GroupSessions =
            {
                new CourseGroupSession { SessionNumber = 1, Date = new DateOnly(2027, 1, 10), StartTime = new TimeSpan(10, 0, 0), DurationMinutes = 60, TeachingModeId = 1, Status = CourseGroupSessionStatus.PendingConfirmation, CreatedAt = DateTime.UtcNow },
                new CourseGroupSession { SessionNumber = 2, Date = new DateOnly(2027, 1, 17), StartTime = new TimeSpan(10, 0, 0), DurationMinutes = 60, TeachingModeId = 1, Status = CourseGroupSessionStatus.PendingConfirmation, CreatedAt = DateTime.UtcNow },
            }
        };
        db.Courses.Add(course);
        db.SaveChanges();
        return course;
    }

    private static void SeedEnrollments(ApplicationDBContext db, int courseId, int paid, int pending)
    {
        for (var i = 0; i < paid; i++)
            db.Enrollments.Add(new Enrollment
            {
                CourseId = courseId, Kind = EnrollmentKind.OpenGroup,
                EnrollmentStatus = EnrollmentStatus.Active, OwnerUserId = 100 + i,
                ApprovedByTeacherId = 1, AmountDue = 100, CreatedAt = DateTime.UtcNow
            });
        for (var i = 0; i < pending; i++)
            db.Enrollments.Add(new Enrollment
            {
                CourseId = courseId, Kind = EnrollmentKind.OpenGroup,
                EnrollmentStatus = EnrollmentStatus.PendingPayment, OwnerUserId = 200 + i,
                ApprovedByTeacherId = 1, AmountDue = 100, CreatedAt = DateTime.UtcNow
            });
        db.SaveChanges();
    }

    [Fact]
    public async Task TryConfirm_AtMinimum_ConfirmsCohortAndSchedulesSessions()
    {
        using var db = CreateDb();
        var course = SeedCourse(db, minStudents: 2, deadline: DateTime.UtcNow.AddDays(5));
        SeedEnrollments(db, course.Id, paid: 2, pending: 0);
        var (sut, _) = CreateSut(db);

        var confirmed = await sut.TryConfirmAsync(course.Id);

        Assert.True(confirmed);
        var reloaded = await db.Courses.Include(c => c.GroupSessions).FirstAsync(c => c.Id == course.Id);
        Assert.Equal(GroupFormationStatus.Confirmed, reloaded.GroupFormationStatus);
        Assert.NotNull(reloaded.ConfirmedAt);
        Assert.All(reloaded.GroupSessions, gs => Assert.Equal(CourseGroupSessionStatus.Scheduled, gs.Status));
    }

    [Fact]
    public async Task TryConfirm_BelowMinimum_DoesNotConfirm()
    {
        using var db = CreateDb();
        var course = SeedCourse(db, minStudents: 3, deadline: DateTime.UtcNow.AddDays(5));
        SeedEnrollments(db, course.Id, paid: 2, pending: 1);
        var (sut, _) = CreateSut(db);

        var confirmed = await sut.TryConfirmAsync(course.Id);

        Assert.False(confirmed);
        var reloaded = await db.Courses.FirstAsync(c => c.Id == course.Id);
        Assert.Equal(GroupFormationStatus.Forming, reloaded.GroupFormationStatus);
    }

    [Fact]
    public async Task SettleAtDeadline_UnderMinimum_CancelsCohortAndRefundsPaid()
    {
        using var db = CreateDb();
        var course = SeedCourse(db, minStudents: 3, deadline: DateTime.UtcNow.AddMinutes(-1));
        SeedEnrollments(db, course.Id, paid: 2, pending: 1);
        var (sut, refunds) = CreateSut(db);

        var settled = await sut.SettleAtDeadlineAsync(course.Id, DateTime.UtcNow);

        Assert.True(settled);
        var reloaded = await db.Courses.Include(c => c.GroupSessions).FirstAsync(c => c.Id == course.Id);
        Assert.Equal(GroupFormationStatus.Cancelled, reloaded.GroupFormationStatus);
        Assert.NotNull(reloaded.FormationCancelledAt);
        Assert.All(reloaded.GroupSessions, gs => Assert.Equal(CourseGroupSessionStatus.Cancelled, gs.Status));
        Assert.All(await db.Enrollments.Where(e => e.CourseId == course.Id).ToListAsync(),
            e => Assert.Equal(EnrollmentStatus.Cancelled, e.EnrollmentStatus));
        // Only the two paid enrollments are refunded (pending one is just cancelled).
        refunds.Verify(r => r.RefundEnrollmentPaymentsAsync(
            It.IsAny<int>(), It.IsAny<string>(), It.IsAny<int?>(), It.IsAny<CancellationToken>(), It.IsAny<RefundDestination>()),
            Times.Exactly(2));
    }

    [Fact]
    public async Task SettleAtDeadline_AtMinimum_ConfirmsInsteadOfCancelling()
    {
        using var db = CreateDb();
        var course = SeedCourse(db, minStudents: 2, deadline: DateTime.UtcNow.AddMinutes(-1));
        SeedEnrollments(db, course.Id, paid: 2, pending: 0);
        var (sut, refunds) = CreateSut(db);

        var settled = await sut.SettleAtDeadlineAsync(course.Id, DateTime.UtcNow);

        Assert.True(settled);
        var reloaded = await db.Courses.FirstAsync(c => c.Id == course.Id);
        Assert.Equal(GroupFormationStatus.Confirmed, reloaded.GroupFormationStatus);
        refunds.Verify(r => r.RefundEnrollmentPaymentsAsync(
            It.IsAny<int>(), It.IsAny<string>(), It.IsAny<int?>(), It.IsAny<CancellationToken>(), It.IsAny<RefundDestination>()),
            Times.Never);
    }
}
