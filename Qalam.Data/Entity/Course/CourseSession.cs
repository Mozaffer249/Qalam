using System.ComponentModel.DataAnnotations;
using Qalam.Data.Commons;
using Qalam.Data.Entity.Quran;

namespace Qalam.Data.Entity.Course;

public class CourseSession : AuditableEntity
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public int SessionNumber { get; set; }
    public int DurationMinutes { get; set; }

    [MaxLength(150)]
    public string? Title { get; set; }

    [MaxLength(1000)]
    public string? Description { get; set; }

    [MaxLength(500)]
    public string? Notes { get; set; }

    /// <summary>Quran content type for this session (null for non-Quran / all).</summary>
    public int? QuranContentTypeId { get; set; }

    /// <summary>Quran level for this session (null for non-Quran / all).</summary>
    public int? QuranLevelId { get; set; }

    /// <summary>
    /// Fixed calendar date for this session. Set only for Open Group courses (teacher-defined
    /// absolute schedule); null for individual / invitation-group courses where dates are
    /// chosen per enrollment.
    /// </summary>
    public DateOnly? ScheduledDate { get; set; }

    /// <summary>Fixed start time (platform-local) for an Open Group session; null otherwise.</summary>
    public TimeSpan? StartTime { get; set; }

    /// <summary>
    /// Per-session delivery mode override (Online / In-Person) for Open Group sessions.
    /// Null falls back to the course TeachingModeId.
    /// </summary>
    public int? TeachingModeId { get; set; }

    /// <summary>Location for an in-person Open Group session; null for online / other kinds.</summary>
    public int? LocationId { get; set; }

    public Course Course { get; set; } = null!;
    public QuranContentType? QuranContentType { get; set; }
    public QuranLevel? QuranLevel { get; set; }
    public ICollection<CourseSessionUnit> Units { get; set; } = new List<CourseSessionUnit>();
    public ICollection<CourseSessionContentLink> ContentLinks { get; set; } = new List<CourseSessionContentLink>();
}
