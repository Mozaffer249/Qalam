using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Qalam.Data.Entity.Common.Enums;
using Qalam.Infrastructure.context;
using Qalam.Service.Abstracts;

namespace Qalam.Service.Implementations;

public class GroupCourseFormationService : IGroupCourseFormationService
{
    private const string RefundReason = "Open group course cancelled: minimum enrollments not reached by the registration deadline.";

    private readonly ApplicationDBContext _db;
    private readonly INotificationDispatcher _dispatcher;
    private readonly INotificationCopyFactory _copy;
    private readonly IRefundService _refunds;
    private readonly ILogger<GroupCourseFormationService> _logger;

    public GroupCourseFormationService(
        ApplicationDBContext db,
        INotificationDispatcher dispatcher,
        INotificationCopyFactory copy,
        IRefundService refunds,
        ILogger<GroupCourseFormationService> logger)
    {
        _db = db;
        _dispatcher = dispatcher;
        _copy = copy;
        _refunds = refunds;
        _logger = logger;
    }

    public async Task<bool> TryConfirmAsync(int courseId, CancellationToken ct = default)
    {
        var course = await _db.Courses
            .Include(c => c.GroupSessions)
            .FirstOrDefaultAsync(c => c.Id == courseId, ct);

        if (course is null || !course.IsOpenGroup
            || course.GroupFormationStatus != GroupFormationStatus.Forming
            || course.MinStudents is null)
        {
            return false;
        }

        var paidCount = await PaidEnrollmentCountAsync(courseId, ct);
        if (paidCount < course.MinStudents.Value)
            return false;

        var now = DateTime.UtcNow;
        course.GroupFormationStatus = GroupFormationStatus.Confirmed;
        course.ConfirmedAt = now;
        course.UpdatedAt = now;

        foreach (var gs in course.GroupSessions)
        {
            if (gs.Status == CourseGroupSessionStatus.PendingConfirmation)
            {
                gs.Status = CourseGroupSessionStatus.Scheduled;
                gs.UpdatedAt = now;
            }
        }

        await _db.SaveChangesAsync(ct);

        await NotifyEnrolledAsync(courseId, course.Title,
            _ => _copy.EnrollmentApproved(0, course.Title), ct);
        _logger.LogInformation("Open group course {CourseId} confirmed with {Paid} paid enrollments.", courseId, paidCount);
        return true;
    }

    public async Task<bool> SettleAtDeadlineAsync(int courseId, DateTime nowUtc, CancellationToken ct = default)
    {
        var course = await _db.Courses
            .Include(c => c.GroupSessions)
            .FirstOrDefaultAsync(c => c.Id == courseId, ct);

        if (course is null || !course.IsOpenGroup
            || course.GroupFormationStatus != GroupFormationStatus.Forming
            || course.MinStudents is null
            || course.RegistrationDeadline is null
            || course.RegistrationDeadline.Value > nowUtc)
        {
            return false;
        }

        var paidCount = await PaidEnrollmentCountAsync(courseId, ct);
        if (paidCount >= course.MinStudents.Value)
        {
            // Deadline reached at or above the minimum — confirm instead of cancel.
            return await TryConfirmAsync(courseId, ct);
        }

        // Under the minimum at the deadline: dissolve the cohort and refund every paid enrollment.
        var enrollments = await _db.Enrollments
            .Include(e => e.CourseSchedules)
            .Where(e => e.CourseId == courseId && e.Kind == EnrollmentKind.OpenGroup
                        && e.EnrollmentStatus != EnrollmentStatus.Cancelled)
            .ToListAsync(ct);

        foreach (var enrollment in enrollments)
        {
            var wasPaid = enrollment.EnrollmentStatus is EnrollmentStatus.Active or EnrollmentStatus.Completed;

            foreach (var schedule in enrollment.CourseSchedules)
            {
                if (schedule.Status is ScheduleStatus.Scheduled or ScheduleStatus.InProgress)
                {
                    schedule.Status = ScheduleStatus.Cancelled;
                    schedule.CancellationReason = ScheduleCancellationReason.AdminCancel;
                    schedule.UpdatedAt = nowUtc;
                }
            }

            enrollment.EnrollmentStatus = EnrollmentStatus.Cancelled;
            enrollment.CancelledAt = nowUtc;
            enrollment.UpdatedAt = nowUtc;

            if (wasPaid)
            {
                try
                {
                    await _refunds.RefundEnrollmentPaymentsAsync(enrollment.Id, RefundReason, null, ct);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex,
                        "Failed to refund enrollment {EnrollmentId} while dissolving open group course {CourseId}.",
                        enrollment.Id, courseId);
                }
            }
        }

        foreach (var gs in course.GroupSessions)
        {
            if (gs.Status is CourseGroupSessionStatus.PendingConfirmation or CourseGroupSessionStatus.Scheduled)
            {
                gs.Status = CourseGroupSessionStatus.Cancelled;
                gs.CancellationReason = ScheduleCancellationReason.AdminCancel;
                gs.UpdatedAt = nowUtc;
            }
        }

        course.GroupFormationStatus = GroupFormationStatus.Cancelled;
        course.FormationCancelledAt = nowUtc;
        course.UpdatedAt = nowUtc;

        await _db.SaveChangesAsync(ct);

        await NotifyEnrolledAsync(courseId, course.Title,
            _ => _copy.EnrollmentCancelled(0, studentName: null, courseTitle: course.Title), ct);
        _logger.LogInformation(
            "Open group course {CourseId} dissolved at deadline ({Paid} paid, min {Min}); refunds issued.",
            courseId, paidCount, course.MinStudents);
        return true;
    }

    private Task<int> PaidEnrollmentCountAsync(int courseId, CancellationToken ct)
        => _db.Enrollments.AsNoTracking()
            .CountAsync(e => e.CourseId == courseId
                             && e.Kind == EnrollmentKind.OpenGroup
                             && (e.EnrollmentStatus == EnrollmentStatus.Active
                                 || e.EnrollmentStatus == EnrollmentStatus.Completed), ct);

    private async Task NotifyEnrolledAsync(
        int courseId,
        string courseTitle,
        Func<int, NotificationContent> _,
        CancellationToken ct)
    {
        try
        {
            var ownerUserIds = await _db.Enrollments.AsNoTracking()
                .Where(e => e.CourseId == courseId && e.Kind == EnrollmentKind.OpenGroup
                            && e.OwnerUserId != null)
                .Select(e => e.OwnerUserId!.Value)
                .Distinct()
                .ToListAsync(ct);

            if (ownerUserIds.Count == 0)
                return;

            var teacherUserId = await _db.Courses.AsNoTracking()
                .Where(c => c.Id == courseId)
                .Select(c => (int?)c.Teacher.UserId)
                .FirstOrDefaultAsync(ct);

            var content = _(courseId);
            await _dispatcher.NotifyAsync(ownerUserIds.ToArray(), content, ct);
            if (teacherUserId is int tid)
                await _dispatcher.NotifyAsync(new[] { tid }, content, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to dispatch open group formation notifications for course {CourseId}.", courseId);
        }
    }
}
