using Qalam.Data.Commons;
using Qalam.Data.Entity.Common;
using Qalam.Data.Entity.Common.Enums;
using Qalam.Data.Entity.Teacher;
using Qalam.Data.Entity.Teaching;

namespace Qalam.Data.Entity.Course;

/// <summary>
/// جدول جلسات الدورة المحددة
/// </summary>
public class CourseSchedule : AuditableEntity
{
    public int Id { get; set; }

    public int EnrollmentId { get; set; }

    /// <summary>
    /// Fixed-course curriculum session this schedule was generated from. Null for flexible enrollments.
    /// Content for fixed sessions is resolved via <see cref="CourseSessionContentLink"/> on this id.
    /// </summary>
    public int? CourseSessionId { get; set; }

    /// <summary>
    /// Shared cohort session for Open Group courses. Null for individual / invitation-group
    /// enrollments (per-enrollment scheduling, unchanged).
    /// </summary>
    public int? CourseGroupSessionId { get; set; }

    /// <summary>
    /// تاريخ الجلسة
    /// </summary>
    public DateOnly Date { get; set; }

    /// <summary>
    /// Teacher weekly availability slot this session was booked against. Null for Open Group
    /// sessions, whose dates come from the fixed cohort schedule (no availability slot).
    /// </summary>
    public int? TeacherAvailabilityId { get; set; }
    public int DurationMinutes { get; set; }

    /// <summary>
    /// طريقة التدريس
    /// </summary>
    public int TeachingModeId { get; set; }

    /// <summary>
    /// الموقع (مطلوب للتدريس الحضوري)
    /// </summary>
    public int? LocationId { get; set; }

    public ScheduleStatus Status { get; set; } = ScheduleStatus.Scheduled;

    public DateTime? StartedAt { get; set; }

    public DateTime? EndedAt { get; set; }

    /// <summary>Teacher summary note for the whole session (not per-student).</summary>
    public string? TeacherNote { get; set; }

    /// <summary>Teacher presence for this schedule (set on Join / LiveKit join).</summary>
    public SessionAttendanceStatus TeacherAttendanceStatus { get; set; } = SessionAttendanceStatus.Pending;

    /// <summary>When the teacher first joined (CTA or LiveKit).</summary>
    public DateTime? TeacherJoinedAt { get; set; }

    /// <summary>When the teacher last left the live room (cleared on rejoin).</summary>
    public DateTime? TeacherLeftAt { get; set; }

    /// <summary>True while the teacher is currently connected to the live room.</summary>
    public bool TeacherInRoom { get; set; }

    /// <summary>Why the session was cancelled (set with <see cref="ScheduleStatus.Cancelled"/>).</summary>
    public ScheduleCancellationReason? CancellationReason { get; set; }

    /// <summary>Policy case that cancelled/refunded this session, if any.</summary>
    public int? PolicyCaseId { get; set; }

    /// <summary>Original session this one replaces (teacher no-show, technical issue, reschedule).</summary>
    public int? ReplacesScheduleId { get; set; }

    // Navigation Properties
    public Enrollment Enrollment { get; set; } = null!;
    public CourseSession? CourseSession { get; set; }
    public CourseGroupSession? CourseGroupSession { get; set; }
    public TeacherAvailability? TeacherAvailability { get; set; }
    public TeachingMode TeachingMode { get; set; } = null!;
    public Location? Location { get; set; }
    public ICollection<SessionAttendance> Attendances { get; set; } = new List<SessionAttendance>();
    public ICollection<SessionLivePresenceEvent> LivePresenceEvents { get; set; } = new List<SessionLivePresenceEvent>();
    public ICollection<SessionComplaint> Complaints { get; set; } = new List<SessionComplaint>();
    public ICollection<SessionAuditLog> AuditLogs { get; set; } = new List<SessionAuditLog>();
}
