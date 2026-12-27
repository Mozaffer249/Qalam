using Qalam.Data.DTOs.Teacher;
using Qalam.Data.Entity.Common.Enums;

namespace Qalam.Data.DTOs.Course;

/// <summary>
/// DTO for creating a course (teacher). When <see cref="Publish"/> is false, status is Draft.
/// </summary>
public class CreateCourseDto
{
    public string Title { get; set; } = default!;
    public string? Description { get; set; }
    public int TeacherSubjectId { get; set; }
    public int TeachingModeId { get; set; }
    public int SessionTypeId { get; set; }
    public bool IsFlexible { get; set; }
    public int? SessionDurationMinutes { get; set; }
    public decimal Price { get; set; }
    public string? Currency { get; set; }
    public string? MarketCode { get; set; }
    public int? MaxStudents { get; set; }
    public bool CanIncludeInPackages { get; set; }
    public string? ImageUrl { get; set; }

    /// <summary>
    /// When true, this is an Open Group course: students enroll and pay independently against a
    /// fixed cohort schedule. Requires SessionType "group", MinStudents, RegistrationDeadline, and
    /// absolute date/time on every session. Default false (individual / invitation-group).
    /// </summary>
    public bool IsOpenGroup { get; set; }

    /// <summary>Minimum paid enrollments to confirm an Open Group cohort (>= 2, <= MaxStudents).</summary>
    public int? MinStudents { get; set; }

    /// <summary>Enrollment cutoff (UTC) for an Open Group course.</summary>
    public DateTime? RegistrationDeadline { get; set; }

    public List<CreateCourseSessionDto>? Sessions { get; set; }
    /// <summary>
    /// When true (default), course is created as Published; when false, as Draft.
    /// </summary>
    public bool Publish { get; set; } = true;
}

public class CourseSessionDto
{
    public int Id { get; set; }
    public int SessionNumber { get; set; }
    public int DurationMinutes { get; set; }
    public string? Title { get; set; }
    public string? Description { get; set; }
    public string? Notes { get; set; }
    public int? QuranContentTypeId { get; set; }
    public int? QuranLevelId { get; set; }
    /// <summary>Fixed date for Open Group sessions; null for individual / invitation-group.</summary>
    public DateOnly? ScheduledDate { get; set; }
    /// <summary>Fixed start time for Open Group sessions.</summary>
    public TimeSpan? StartTime { get; set; }
    public int? TeachingModeId { get; set; }
    public int? LocationId { get; set; }
    public List<CourseSessionUnitDto> Units { get; set; } = new();
}

public class CourseSessionUnitDto
{
    public int Id { get; set; }
    public int? ContentUnitId { get; set; }
    /// <summary>Teacher/edit responses: keep bilingual fields.</summary>
    public string? ContentUnitNameEn { get; set; }
    public string? ContentUnitNameAr { get; set; }
    /// <summary>Student catalog: single culture-selected name.</summary>
    public string? ContentUnitName { get; set; }
    public int? LessonId { get; set; }
    public string? LessonNameEn { get; set; }
    public string? LessonNameAr { get; set; }
    /// <summary>Student catalog: single culture-selected name.</summary>
    public string? LessonName { get; set; }
    /// <summary>Free-text "Other" unit label when no catalog unit/lesson is set.</summary>
    public string? CustomUnitLabel { get; set; }
}

public class CreateCourseSessionDto
{
    public int DurationMinutes { get; set; }
    public string? Title { get; set; }
    public string? Description { get; set; }
    public string? Notes { get; set; }
    /// <summary>Required when the course subject is in the Quran domain; must be null otherwise.</summary>
    public int? QuranContentTypeId { get; set; }
    /// <summary>Required when the course subject is in the Quran domain; must be null otherwise.</summary>
    public int? QuranLevelId { get; set; }

    /// <summary>Fixed calendar date — required for Open Group courses, must be null otherwise.</summary>
    public DateOnly? ScheduledDate { get; set; }
    /// <summary>Fixed start time (platform-local) — required for Open Group courses.</summary>
    public TimeSpan? StartTime { get; set; }
    /// <summary>Per-session delivery mode override (Online/In-Person) for Open Group; null falls back to course mode.</summary>
    public int? TeachingModeId { get; set; }
    /// <summary>Location for an in-person Open Group session.</summary>
    public int? LocationId { get; set; }

    public List<CreateCourseSessionUnitDto>? Units { get; set; }
}

public class CreateCourseSessionUnitDto
{
    /// <summary>Exactly one of ContentUnitId, LessonId, or a non-empty CustomUnitLabel must be set.</summary>
    public int? ContentUnitId { get; set; }
    public int? LessonId { get; set; }
    /// <summary>Free-text "Other" unit label. Mutually exclusive with ContentUnitId and LessonId.</summary>
    public string? CustomUnitLabel { get; set; }
}

/// <summary>
/// Body for PUT /Teacher/TeacherCourse/{courseId}/Sessions/{sessionId}/Units — replaces the
/// session's entire unit/lesson coverage. Reuses CreateCourseSessionUnitDto so create + update
/// share the same payload shape.
/// </summary>
public class UpdateCourseSessionUnitsDto
{
    public List<CreateCourseSessionUnitDto> Units { get; set; } = new();
}

/// <summary>
/// Body for PUT /Teacher/TeacherCourse/{courseId}/Sessions/{sessionId} — edits a session's outline.
/// Duration and order are fixed after create (they drive pricing and schedules).
/// </summary>
public class UpdateCourseSessionDto
{
    public string? Title { get; set; }
    public string? Description { get; set; }
    public string? Notes { get; set; }
    /// <summary>Required when the course subject is in the Quran domain; must be null otherwise.</summary>
    public int? QuranContentTypeId { get; set; }
    /// <summary>Required when the course subject is in the Quran domain; must be null otherwise.</summary>
    public int? QuranLevelId { get; set; }
}

/// <summary>
/// DTO for updating a course. Id can be on command (route).
/// </summary>
public class UpdateCourseDto
{
    public string Title { get; set; } = default!;
    public string? Description { get; set; }
    public int TeacherSubjectId { get; set; }
    public int TeachingModeId { get; set; }
    public int SessionTypeId { get; set; }
    public bool IsFlexible { get; set; }
    public int? SessionDurationMinutes { get; set; }
    public decimal Price { get; set; }
    public string? Currency { get; set; }
    public string? MarketCode { get; set; }
    public int? MaxStudents { get; set; }
    public bool CanIncludeInPackages { get; set; }
    public string? ImageUrl { get; set; }
    public bool IsOpenGroup { get; set; }
    public int? MinStudents { get; set; }
    public DateTime? RegistrationDeadline { get; set; }
}

/// <summary>
/// Response from POST /Teacher/TeacherCourse/upload-image.
/// </summary>
public class CourseImageUploadResultDto
{
    public string ImageUrl { get; set; } = default!;
}

/// <summary>
/// Course list item with optional display names from includes.
/// </summary>
public class CourseListItemDto
{
    public int Id { get; set; }
    public string Title { get; set; } = default!;
    public string? DescriptionShort { get; set; }
    public int TeacherId { get; set; }
    public int DomainId { get; set; }
    public string? DomainNameEn { get; set; }
    public string? DomainNameAr { get; set; }
    public int SubjectId { get; set; }
    public string? SubjectNameEn { get; set; }
    public string? SubjectNameAr { get; set; }
    public int TeachingModeId { get; set; }
    public string? TeachingModeNameEn { get; set; }
    public string? TeachingModeNameAr { get; set; }
    public int SessionTypeId { get; set; }
    public string? SessionTypeNameEn { get; set; }
    public string? SessionTypeNameAr { get; set; }
    public CourseStatus Status { get; set; }
    public bool IsActive { get; set; }
    public decimal Price { get; set; }
    public string? Currency { get; set; }
    public string? MarketCode { get; set; }
    /// <summary>Teacher's own earnings per hour (projected share).</summary>
    public decimal? TeacherEarningsPerHour { get; set; }
    /// <summary>Teacher's own earnings for the whole package (projected share); null when duration is unknown.</summary>
    public decimal? ProjectedTeacherEarnings { get; set; }
    /// <summary>Teacher share of session 1, lost when the student uses their free first session (not subtracted above).</summary>
    public decimal? FreeSessionTeacherDeduction { get; set; }
    public int? SessionsCount { get; set; }
    public int TotalMinutes { get; set; }
    public int RegisteredCount { get; set; }
    public int? MaxStudents { get; set; }
    public bool HasBlockingEnrollments { get; set; }
    public bool CanEdit { get; set; }
}

/// <summary>
/// Full course details for GetById, with related entity names.
/// </summary>
public class CourseDetailDto
{
    public int Id { get; set; }
    public string Title { get; set; } = default!;
    public string? Description { get; set; }
    public bool IsActive { get; set; }
    public int TeacherId { get; set; }
    public string? TeacherDisplayName { get; set; }
    public int DomainId { get; set; }
    public string? DomainNameEn { get; set; }
    public string? DomainNameAr { get; set; }
     public int? TeacherSubjectId { get; set; }
    public string? SubjectNameEn { get; set; }
    public string? SubjectNameAr { get; set; }
    public int? CurriculumId { get; set; }
    public string? CurriculumNameEn { get; set; }
    public string? CurriculumNameAr { get; set; }
    public int? LevelId { get; set; }
    public string? LevelNameEn { get; set; }
    public string? LevelNameAr { get; set; }
    public int? GradeId { get; set; }
    public string? GradeNameEn { get; set; }
    public string? GradeNameAr { get; set; }
    public int TeachingModeId { get; set; }
    public string? TeachingModeNameEn { get; set; }
    public string? TeachingModeNameAr { get; set; }
    public int SessionTypeId { get; set; }
    public string? SessionTypeNameEn { get; set; }
    public string? SessionTypeNameAr { get; set; }
    public bool IsFlexible { get; set; }
    public int? SessionsCount { get; set; }
    public int? SessionDurationMinutes { get; set; }
    public decimal Price { get; set; }
    public string? Currency { get; set; }
    public string? MarketCode { get; set; }
    public int? MaxStudents { get; set; }
    public bool CanIncludeInPackages { get; set; }
    public string? ImageUrl { get; set; }
    public CourseStatus Status { get; set; }

    // Open Group cohort fields (null / default for individual & invitation-group courses).
    public bool IsOpenGroup { get; set; }
    public int? MinStudents { get; set; }
    public DateTime? RegistrationDeadline { get; set; }
    public GroupFormationStatus GroupFormationStatus { get; set; }
    public DateTime? ConfirmedAt { get; set; }
    /// <summary>Count of enrollments that have paid (Active/Completed) — open group roster size.</summary>
    public int PaidEnrollmentsCount { get; set; }
    /// <summary>Count of enrollments awaiting payment.</summary>
    public int PendingEnrollmentsCount { get; set; }
    /// <summary>Remaining seats (MaxStudents - paid), null when no cap.</summary>
    public int? AvailableSeats { get; set; }

    /// <summary>
    /// True when Active or Completed enrollments exist (blocks core edits).
    /// </summary>
    public bool HasBlockingEnrollments { get; set; }
    /// <summary>
    /// False when paused or has blocking enrollments.
    /// </summary>
    public bool CanEdit { get; set; }
    /// <summary>
    /// True when this course's domain still requires an unpaid proof (interview) session.
    /// </summary>
    public bool InterviewPending { get; set; }
    /// <summary>False until first completed session unlocks the domain level.</summary>
    public bool HasCompletedInterviewSession { get; set; }
    public decimal? EarningsPricePerHour { get; set; }
    /// <summary>Effective share used for payouts (0% while domain interview pending).</summary>
    public decimal? TeacherSharePct { get; set; }
    public decimal? LevelSharePct { get; set; }
    /// <summary>Custom override, else level share, else effective — for teacher UI.</summary>
    public decimal? ProjectedSharePct { get; set; }
    /// <summary>Package earnings at <see cref="ProjectedSharePct"/>.</summary>
    public decimal? ProjectedTeacherEarnings { get; set; }
    /// <summary>Teacher share of session 1, lost when the student uses their free first session (not subtracted above).</summary>
    public decimal? FreeSessionTeacherDeduction { get; set; }
    /// <summary>Teacher's own earnings per hour at <see cref="ProjectedSharePct"/>.</summary>
    public decimal? TeacherEarningsPerHour { get; set; }
    public decimal? EstimatedPackageTotal { get; set; }
    public int? TotalMinutes { get; set; }
    /// <summary>
    /// Units for this course's TeacherSubject when CanTeachFullSubject is false; null otherwise.
    /// </summary>
    public List<TeacherSubjectUnitResponseDto>? Units { get; set; }
    public List<CourseSessionDto>? Sessions { get; set; }
}

/// <summary>
/// Student catalog list item (published courses).
/// </summary>
public class CourseCatalogItemDto
{
    public int Id { get; set; }
    public string Title { get; set; } = default!;
    public string? DescriptionShort { get; set; }
    public string? ImageUrl { get; set; }
    public string? TeacherDisplayName { get; set; }
    public string? TeacherBio { get; set; }
    public decimal TeacherAverageReview { get; set; }
    public int EnrollmentsCount { get; set; }
    public int DomainId { get; set; }
    public string? DomainName { get; set; }
    public int SubjectId { get; set; }
    public string? SubjectName { get; set; }
    public int TeachingModeId { get; set; }
    public string? TeachingModeName { get; set; }
    public int SessionTypeId { get; set; }
    public string? SessionTypeName { get; set; }
    public decimal Price { get; set; }
    public string? Currency { get; set; }
    public string? MarketCode { get; set; }
    public int? MaxStudents { get; set; }
    public int? AvailableSeats { get; set; }
    public bool IsFlexible { get; set; }
    public bool IsOpenGroup { get; set; }
    public int? MinStudents { get; set; }
    public int EnrolledCount { get; set; }
    public DateTime? RegistrationDeadline { get; set; }
    public GroupFormationStatus GroupFormationStatus { get; set; }
    public int? SessionsCount { get; set; }
    public int? SessionDurationMinutes { get; set; }
    /// <summary>True when this package can use the viewer's unused lifetime free trial.</summary>
    public bool IsFreeTrialEligible { get; set; }
    /// <summary>First-session credit when eligible; otherwise 0.</summary>
    public decimal FreeSessionCredit { get; set; }
    /// <summary>Net payable after free-session credit (equals Price when not eligible).</summary>
    public decimal AmountDue { get; set; }
}

/// <summary>
/// Student catalog course detail (single published course page).
/// Lookup names are culture-selected (Accept-Language / lang query).
/// </summary>
public class CourseCatalogDetailDto
{
    public int Id { get; set; }
    public string Title { get; set; } = default!;
    public string? Description { get; set; }
    public string? ImageUrl { get; set; }
    public int TeacherId { get; set; }
    public string? TeacherDisplayName { get; set; }
    public int DomainId { get; set; }
    public string? DomainName { get; set; }
    public int SubjectId { get; set; }
    public string? SubjectName { get; set; }
    public int? CurriculumId { get; set; }
    public string? CurriculumName { get; set; }
    public int? LevelId { get; set; }
    public string? LevelName { get; set; }
    public int? GradeId { get; set; }
    public string? GradeName { get; set; }
    public int TeachingModeId { get; set; }
    public string? TeachingModeName { get; set; }
    public int SessionTypeId { get; set; }
    public string? SessionTypeName { get; set; }
    /// <summary>Lookup code (e.g. <c>group</c>, <c>individual</c>) for client branching.</summary>
    public string? SessionTypeCode { get; set; }
    public bool IsFlexible { get; set; }
    public int? SessionsCount { get; set; }
    public int? SessionDurationMinutes { get; set; }
    public decimal Price { get; set; }
    public string? Currency { get; set; }
    public string? MarketCode { get; set; }
    public int? MaxStudents { get; set; }
    public int? AvailableSeats { get; set; }

    // Open Group cohort fields (null / default for other course kinds).
    public bool IsOpenGroup { get; set; }
    public int? MinStudents { get; set; }
    public DateTime? RegistrationDeadline { get; set; }
    public GroupFormationStatus GroupFormationStatus { get; set; }
    public int EnrolledCount { get; set; }
    /// <summary>True when the student can still enroll (open, not full, before deadline, not cancelled).</summary>
    public bool CanEnroll { get; set; }
    /// <summary>Machine-readable reason enrollment is closed (FULL / DEADLINE_PASSED / CANCELLED / NOT_PUBLISHED); null when open.</summary>
    public string? EnrollmentClosedReason { get; set; }

    public List<CourseSessionDto>? Sessions { get; set; }
    /// <summary>True when this package can use the viewer's unused lifetime free trial.</summary>
    public bool IsFreeTrialEligible { get; set; }
    /// <summary>First-session credit when eligible; otherwise 0.</summary>
    public decimal FreeSessionCredit { get; set; }
    /// <summary>Net payable after free-session credit (equals Price when not eligible).</summary>
    public decimal AmountDue { get; set; }
}

/// <summary>
/// Student catalog index item (slim UI model).
/// Lookup names are culture-selected (Accept-Language / lang query).
/// </summary>
public class CourseCatalogIndexItemDto
{
    public int Id { get; set; }
    public string Title { get; set; } = default!;
    public string? ImageUrl { get; set; }
    public decimal Price { get; set; }
    public string? Currency { get; set; }
    public string? MarketCode { get; set; }

    public string? TeacherDisplayName { get; set; }
    public decimal TeacherAverageReview { get; set; }

    public string? DomainName { get; set; }
    public string? CurriculumName { get; set; }
    public string? LevelName { get; set; }
    public string? GradeName { get; set; }
    public string? SubjectName { get; set; }
    public string? TeachingModeName { get; set; }
    public string? SessionTypeName { get; set; }

    public int? SessionsCount { get; set; }
    public int? SessionDurationMinutes { get; set; }
    public int? TotalDurationMinutes { get; set; }
    /// <summary>True when this package can use the viewer's unused lifetime free trial.</summary>
    public bool IsFreeTrialEligible { get; set; }
    /// <summary>First-session credit when eligible; otherwise 0.</summary>
    public decimal FreeSessionCredit { get; set; }
    /// <summary>Net payable after free-session credit (equals Price when not eligible).</summary>
    public decimal AmountDue { get; set; }
}
