using Qalam.Data.Entity.Course;
using Qalam.Infrastructure.InfrastructureBases;

namespace Qalam.Infrastructure.Abstracts;

public interface ICourseScheduleRepository : IGenericRepositoryAsync<CourseSchedule>
{
    Task AcquireTeacherBookingLockAsync(int teacherId, CancellationToken ct);

    /// <summary>
    /// Transaction-scoped <c>sp_getapplock</c> on <c>student-booking:{studentId}</c>. Serializes concurrent
    /// OSR / enrollment submits for the same learner so the cross-OSR slot clash check cannot be bypassed
    /// by two simultaneous requests landing between the SELECT and the INSERT.
    /// </summary>
    Task AcquireStudentBookingLockAsync(int studentId, CancellationToken ct);

    /// <summary>
    /// Transaction-scoped <c>sp_getapplock</c> on <c>course-capacity:{courseId}</c>. Serializes concurrent
    /// Open Group enrollment submits for the same course so the seat-capacity check cannot be oversold by
    /// two simultaneous enrolls landing between the COUNT and the INSERT.
    /// </summary>
    Task AcquireCourseCapacityLockAsync(int courseId, CancellationToken ct);
    Task<DateTime?> GetPackageStudyEndAsync(int enrollmentId, CancellationToken ct);
    /// <summary>
    /// Returns the (Date, TeacherAvailabilityId) pairs already booked (Status = Scheduled)
    /// within the given window for any of the supplied availability ids. Used at submit time
    /// for conflict detection and at payment time for race-loser handling.
    /// </summary>
    Task<HashSet<(DateOnly Date, int TeacherAvailabilityId)>> GetScheduledSlotsAsync(
        DateOnly fromDate,
        DateOnly toDate,
        IReadOnlyCollection<int> teacherAvailabilityIds,
        CancellationToken ct);

    /// <summary>
    /// Booked-slot lookup for the availability-match endpoint: returns the date + time window of
    /// every Scheduled CourseSchedule the teacher already owns within [from, to]. Used to flag
    /// conflicts on a student's proposed session timing.
    /// </summary>
    Task<List<(DateOnly Date, TimeSpan Start, TimeSpan End)>> GetTeacherBookedSlotsInRangeAsync(
        int teacherId,
        DateOnly fromDate,
        DateOnly toDate,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Tracking load with Enrollment.Participants, Attendances, and TimeSlot for lifecycle operations.
    /// </summary>
    Task<CourseSchedule?> GetByIdForLifecycleAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Schedules still Scheduled/InProgress whose platform-local end has been reached
    /// (<c>endUtc &lt;= utcNow</c>, no end grace). Returned tracked with Participants + Attendances.
    /// </summary>
    Task<List<CourseSchedule>> GetOverdueForAutoCompleteAsync(
        DateTime utcNow,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Scheduled sessions whose platform-local start has passed and end has not yet passed
    /// (<c>startUtc &lt;= utcNow &amp;&amp; endUtc &gt; utcNow</c>). Returned tracked for auto InProgress.
    /// </summary>
    Task<List<CourseSchedule>> GetDueForAutoStartAsync(
        DateTime utcNow,
        CancellationToken cancellationToken = default);

    /// <summary>Tracked load for admin attendance/cancel actions.</summary>
    Task<CourseSchedule?> GetByIdForAdminActionAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>Tracked load with enrollment participants for complaint filing.</summary>
    Task<CourseSchedule?> GetWithParticipantsForComplaintAsync(int id, CancellationToken cancellationToken = default);

    Task<int?> GetEnrollmentIdByScheduleIdAsync(int scheduleId, CancellationToken cancellationToken = default);

    Task<bool> IsCompletedAsync(int scheduleId, CancellationToken cancellationToken = default);

    Task<int> GetCourseTeacherIdAsync(int courseId, CancellationToken cancellationToken = default);

    Task<CourseSchedule?> GetByIdNoTrackingAsync(int id, CancellationToken cancellationToken = default);
}
