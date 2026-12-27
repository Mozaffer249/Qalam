using System.ComponentModel.DataAnnotations.Schema;
using Qalam.Data.Commons;
using Qalam.Data.Entity.Common.Enums;
using Qalam.Data.Entity.Education;
using Qalam.Data.Entity.Teaching;

namespace Qalam.Data.Entity.Course;

/// <summary>
/// الدورة التعليمية
/// </summary>
public class Course : AuditableEntity
{
    public int Id { get; set; }
    
    /// <summary>
    /// عنوان الدورة
    /// </summary>
    public string Title { get; set; } = default!;
    
    /// <summary>
    /// وصف الدورة
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Optional image URL for course cards/details.
    /// </summary>
    public string? ImageUrl { get; set; }
    
    /// <summary>
    /// هل الدورة نشطة؟
    /// </summary>
    public bool IsActive { get; set; } = true;
    
    public int TeacherId { get; set; }
    
    /// <summary>
    /// المادة المحددة من المعلم (مع المنهج والمستوى والصف والوحدات)
    /// </summary>
    public int TeacherSubjectId { get; set; }
    
    /// <summary>
    /// طريقة التدريس (حضوري/عن بعد)
    /// </summary>
    public int TeachingModeId { get; set; }
    
    /// <summary>
    /// نوع الجلسة (فردي/جماعي)
    /// </summary>
    public int SessionTypeId { get; set; }
    
    /// <summary>
    /// هل الدورة مرنة (بدون عدد جلسات محدد)؟
    /// </summary>
    public bool IsFlexible { get; set; }
    
    /// <summary>
    /// مدة الجلسة بالدقائق
    /// </summary>
    public int? SessionDurationMinutes { get; set; }
    
    /// <summary>
    /// السعر
    /// </summary>
    public decimal Price { get; set; }
    
    /// <summary>
    /// الحد الأقصى للطلاب (للجلسات الجماعية)
    /// </summary>
    public int? MaxStudents { get; set; }

    /// <summary>
    /// True for an Open Group course: students browse and enroll directly (no invitations),
    /// each paying independently against a fixed cohort schedule. SessionTypeId is still "group".
    /// False for individual and invitation-based group courses (backward compatible default).
    /// </summary>
    public bool IsOpenGroup { get; set; } = false;

    /// <summary>
    /// Minimum paid enrollments required to confirm an open group cohort.
    /// Required (>= 2 and <= MaxStudents) when IsOpenGroup; null otherwise.
    /// </summary>
    public int? MinStudents { get; set; }

    /// <summary>
    /// Enrollment cutoff (UTC) for an open group course. After this, if paid count is below
    /// MinStudents the cohort is cancelled and refunded. Null for non-open-group courses.
    /// </summary>
    public DateTime? RegistrationDeadline { get; set; }

    /// <summary>
    /// Open group cohort formation state. NotApplicable for other course kinds.
    /// </summary>
    public GroupFormationStatus GroupFormationStatus { get; set; } = GroupFormationStatus.NotApplicable;

    /// <summary>When the open group cohort reached MinStudents paid enrollments.</summary>
    public DateTime? ConfirmedAt { get; set; }

    /// <summary>When the open group cohort was dissolved for insufficient enrollments.</summary>
    public DateTime? FormationCancelledAt { get; set; }

    /// <summary>
    /// هل يمكن تضمينها في الباقات؟
    /// </summary>
    public bool CanIncludeInPackages { get; set; } = false;

    public CourseStatus Status { get; set; } = CourseStatus.Draft;
    
    // Navigation Properties
    public Teacher.Teacher Teacher { get; set; } = null!;
    public Teacher.TeacherSubject TeacherSubject { get; set; } = null!;
    public TeachingMode TeachingMode { get; set; } = null!;
    public SessionType SessionType { get; set; } = null!;
    
    public ICollection<CourseEnrollmentRequest> CourseEnrollmentRequests { get; set; } = new List<CourseEnrollmentRequest>();
    public ICollection<Enrollment> Enrollments { get; set; } = new List<Enrollment>();
    public ICollection<CourseSession> Sessions { get; set; } = new List<CourseSession>();

    /// <summary>
    /// Canonical shared cohort sessions for an open group course (empty for other kinds).
    /// </summary>
    public ICollection<CourseGroupSession> GroupSessions { get; set; } = new List<CourseGroupSession>();
    
    // Computed Properties (محسوبة من TeacherSubject)
    
    /// <summary>
    /// المجال التعليمي (محسوب من TeacherSubject)
    /// </summary>
    [NotMapped]
    public int DomainId => TeacherSubject?.Subject?.DomainId ?? 0;
    
    /// <summary>
    /// المادة (محسوبة من TeacherSubject)
    /// </summary>
    [NotMapped]
    public int SubjectId => TeacherSubject?.SubjectId ?? 0;
    
    /// <summary>
    /// المنهج (محسوب من Subject عبر TeacherSubject)
    /// </summary>
    [NotMapped]
    public int? CurriculumId => TeacherSubject?.Subject?.CurriculumId;

    /// <summary>
    /// المستوى (محسوب من Subject عبر TeacherSubject)
    /// </summary>
    [NotMapped]
    public int? LevelId => TeacherSubject?.Subject?.LevelId;

    /// <summary>
    /// الصف (محسوب من Subject عبر TeacherSubject)
    /// </summary>
    [NotMapped]
    public int? GradeId => TeacherSubject?.Subject?.GradeId;

    // Navigation Properties للعرض (محسوبة من Subject عبر TeacherSubject)

    [NotMapped]
    public EducationDomain? Domain => TeacherSubject?.Subject?.Domain;

    [NotMapped]
    public Subject? Subject => TeacherSubject?.Subject;

    [NotMapped]
    public Curriculum? Curriculum => TeacherSubject?.Subject?.Curriculum;

    [NotMapped]
    public EducationLevel? Level => TeacherSubject?.Subject?.Level;

    [NotMapped]
    public Grade? Grade => TeacherSubject?.Subject?.Grade;
    
    /// <summary>
    /// المقاعد المتاحة (للجلسات الجماعية) - غير مخزنة في قاعدة البيانات
    /// </summary>
    [NotMapped]
    public int AvailableSeats => MaxStudents.HasValue
        ? MaxStudents.Value - Enrollments.Count(e => e.EnrollmentStatus == EnrollmentStatus.Active)
        : int.MaxValue;

    /// <summary>
    /// عدد الجلسات (محسوب من Sessions للدورات غير المرنة)
    /// </summary>
    [NotMapped]
    public int? SessionsCount => IsFlexible
        ? null
        : (Sessions != null && Sessions.Count > 0 ? Sessions.Count : (int?)null);
}
