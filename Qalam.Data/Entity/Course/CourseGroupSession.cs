using Qalam.Data.Commons;
using Qalam.Data.Entity.Common;
using Qalam.Data.Entity.Common.Enums;
using Qalam.Data.Entity.Teaching;

namespace Qalam.Data.Entity.Course;

/// <summary>
/// Canonical, shared cohort session for an Open Group course. One row per teacher-defined session
/// (created at publish from the <see cref="CourseSession"/> template). The teacher teaches this single
/// session; every enrolled+paid student gets a per-student <see cref="CourseSchedule"/> row linked back
/// here via <see cref="CourseSchedule.CourseGroupSessionId"/>. Teacher presence, lifecycle status and
/// the LiveKit room are anchored here; per-student finance / LRS / attendance stay on the child
/// CourseSchedule rows (unchanged machinery).
/// </summary>
public class CourseGroupSession : AuditableEntity
{
    public int Id { get; set; }

    public int CourseId { get; set; }

    /// <summary>The template session (content/units) this cohort session was generated from.</summary>
    public int? CourseSessionId { get; set; }

    public int SessionNumber { get; set; }

    /// <summary>Fixed date for the cohort (snapshot of the template, so reschedules don't mutate it).</summary>
    public DateOnly Date { get; set; }

    /// <summary>Fixed platform-local start time.</summary>
    public TimeSpan StartTime { get; set; }

    public int DurationMinutes { get; set; }

    /// <summary>Delivery mode (Online / In-Person).</summary>
    public int TeachingModeId { get; set; }

    /// <summary>Location (required for in-person).</summary>
    public int? LocationId { get; set; }

    public CourseGroupSessionStatus Status { get; set; } = CourseGroupSessionStatus.PendingConfirmation;

    public DateTime? StartedAt { get; set; }

    public DateTime? EndedAt { get; set; }

    /// <summary>Teacher summary note for the whole cohort session.</summary>
    public string? TeacherNote { get; set; }

    public SessionAttendanceStatus TeacherAttendanceStatus { get; set; } = SessionAttendanceStatus.Pending;

    public DateTime? TeacherJoinedAt { get; set; }

    public DateTime? TeacherLeftAt { get; set; }

    public bool TeacherInRoom { get; set; }

    public ScheduleCancellationReason? CancellationReason { get; set; }

    public int? PolicyCaseId { get; set; }

    // Navigation Properties
    public Course Course { get; set; } = null!;
    public CourseSession? CourseSession { get; set; }
    public TeachingMode TeachingMode { get; set; } = null!;
    public Location? Location { get; set; }

    /// <summary>Per-student schedule rows that share this cohort session.</summary>
    public ICollection<CourseSchedule> CourseSchedules { get; set; } = new List<CourseSchedule>();
}
