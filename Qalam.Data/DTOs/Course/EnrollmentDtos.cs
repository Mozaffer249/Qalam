using Qalam.Data.Entity.Common.Enums;

namespace Qalam.Data.DTOs.Course;

/// <summary>
/// DTO for requesting enrollment in a course. UserId from auth.
/// </summary>
public class CreateEnrollmentRequestDto
{
    /// <summary>
    /// Learners to enroll that the caller owns (self and/or guardian children).
    /// Omit or send an empty list to enroll only the authenticated user (resolved server-side from their student profile).
    /// Send explicit ids when enrolling only children, or yourself together with children.
    /// </summary>
    public List<int> StudentIds { get; set; } = new();
    public int CourseId { get; set; }

    /// <summary>
    /// Optional teacher-subject scope for per-session content units / lessons.
    /// When set, must equal <c>Course.TeacherSubjectId</c>; each <c>Units</c> row in <see cref="SelectedSessionSlots"/>
    /// and <see cref="ProposedSessions"/> is hard-validated against the teacher's <c>TeacherSubjectUnits</c> repertoire.
    /// When null, units are accepted as long as the FK exists in <c>ContentUnits</c> / <c>Lessons</c> (free-form).
    /// </summary>
    public int? TeacherSubjectId { get; set; }

    public string? Notes { get; set; }
    /// <summary>
    /// One entry per course session: concrete date and teacher weekly slot (from availability API).
    /// </summary>
    public List<SelectedSessionSlotDto> SelectedSessionSlots { get; set; } = new();
    /// <summary>
    /// الطلاب المدعوين (يحتاجون قبول الدعوة)
    /// </summary>
    public List<int> InvitedStudentIds { get; set; } = new();
    /// <summary>
    /// Optional per-session outline (duration, titles) for flexible courses. When omitted, the server derives
    /// duration from each chosen availability time slot and does not require a fixed session count beyond the calendar picks.
    /// </summary>
    public List<CreateProposedSessionDto> ProposedSessions { get; set; } = new();

    /// <summary>
    /// Optional preferred first session date. When omitted, the server uses today (UTC).
    /// </summary>
    public DateOnly? PreferredStartDate { get; set; }

    /// <summary>
    /// Optional latest date to complete all sessions. When omitted, submit-time scheduling
    /// does not enforce an end window; a default range is stored for payment/detail flows.
    /// </summary>
    public DateOnly? PreferredEndDate { get; set; }
}

public class SelectedSessionSlotDto
{
    public int SessionNumber { get; set; }
    public int TeacherAvailabilityId { get; set; }
    public DateOnly Date { get; set; }

    /// <summary>
    /// Content units / lessons covered in this session. Each row must set exactly one of
    /// <see cref="EnrollmentSessionUnitDto.ContentUnitId"/> or <see cref="EnrollmentSessionUnitDto.LessonId"/>.
    /// Same shape scenario 2 uses on <c>OpenSessionRequestSessionUnit</c>.
    /// </summary>
    public List<EnrollmentSessionUnitDto> Units { get; set; } = new();
}

/// <summary>
/// One content unit OR lesson covered in a session of a course enrollment request.
/// Exactly one of <see cref="ContentUnitId"/> or <see cref="LessonId"/> must be set.
/// </summary>
public class EnrollmentSessionUnitDto
{
    public int? ContentUnitId { get; set; }
    public int? LessonId { get; set; }

    /// <summary>Resolved name in response payloads. Ignored on request.</summary>
    public string? ContentUnitNameEn { get; set; }
    /// <summary>Resolved name in response payloads. Ignored on request.</summary>
    public string? LessonNameEn { get; set; }
}

/// <summary>
/// Concrete schedule slot (date + slot + duration) for each session.
/// </summary>
public class ProposedScheduleSlotDto
{
    public int SessionNumber { get; set; }
    public DateOnly Date { get; set; }
    public int TeacherAvailabilityId { get; set; }
    public int DurationMinutes { get; set; }
    public string? Title { get; set; }
}

public class CreateProposedSessionDto
{
    public int SessionNumber { get; set; }
    public int DurationMinutes { get; set; }
    public string? Title { get; set; }
    public string? Notes { get; set; }

    /// <summary>
    /// Content units / lessons covered in this proposed session. Same validation rules as
    /// <see cref="SelectedSessionSlotDto.Units"/>.
    /// </summary>
    public List<EnrollmentSessionUnitDto> Units { get; set; } = new();
}

public class EnrollmentRequestProposedSessionDto
{
    public int SessionNumber { get; set; }
    public int DurationMinutes { get; set; }
    public string? Title { get; set; }
    public string? Notes { get; set; }

    /// <summary>Content units / lessons covered in this session, with resolved names.</summary>
    public List<EnrollmentSessionUnitDto> Units { get; set; } = new();
}

public class EnrollmentRequestGroupMemberDto
{
    public int StudentId { get; set; }
    public string? StudentName { get; set; }
    public GroupMemberType MemberType { get; set; }
    public GroupMemberConfirmationStatus ConfirmationStatus { get; set; }
    public DateTime? ConfirmedAt { get; set; }
    public int? ConfirmedByUserId { get; set; }
}

public class RespondToGroupEnrollmentInviteDto
{
    public int StudentId { get; set; }
    public GroupMemberConfirmationStatus Decision { get; set; }
}

/// <summary>
/// Enrollment request list item (my requests).
/// </summary>
public class EnrollmentRequestListItemDto
{
    /// <summary>
    /// Pending/approval request row id (<c>CourseEnrollmentRequest</c>). Do not use this for payment;
    /// after approval, call GET Student/Enrollments and use <see cref="EnrollmentListItemDto.Id"/> as <c>enrollmentId</c>.
    /// </summary>
    public int Id { get; set; }
    public int CourseId { get; set; }
    public string CourseTitle { get; set; } = default!;
    public string? CourseImageUrl { get; set; }
    public string? TeacherDisplayName { get; set; }
    public string? SubjectName { get; set; }
    public int TeachingModeId { get; set; }
    public string? TeachingModeNameEn { get; set; }
    public EnrollmentKind Kind { get; set; }
    public int? SessionsCount { get; set; }
    public decimal? EstimatedTotalPrice { get; set; }
    public RequestStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? Notes { get; set; }
    public DateOnly PreferredStartDate { get; set; }
    public DateOnly PreferredEndDate { get; set; }

    /// <summary>True when any Invited member is still Pending.</summary>
    public bool HasPendingInvites { get; set; }

    /// <summary>Linked enrollment id when artifacts exist.</summary>
    public int? EnrollmentId { get; set; }

    public EnrollmentStatus? EnrollmentStatus { get; set; }

    /// <summary>True when this request's package can still use the learner's unused free trial.</summary>
    public bool IsFreeTrialEligible { get; set; }
    /// <summary>First-session credit when eligible; otherwise 0.</summary>
    public decimal FreeSessionCredit { get; set; }
    /// <summary>Net payable after free-session credit (equals EstimatedTotalPrice when not eligible).</summary>
    public decimal? AmountDue { get; set; }
}

/// <summary>
/// Enrollment request detail (single request with course summary).
/// </summary>
public class EnrollmentRequestDetailDto
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public string CourseTitle { get; set; } = default!;
    public string? CourseDescriptionShort { get; set; }
    /// <summary>Course package total (not hourly).</summary>
    public decimal CoursePrice { get; set; }
    public int TeachingModeId { get; set; }
    public string? TeachingModeNameEn { get; set; }
    public int SessionTypeId { get; set; }
    public string? SessionTypeNameEn { get; set; }
    public RequestStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? Notes { get; set; }
    public int TotalMinutes { get; set; }
    public decimal EstimatedTotalPrice { get; set; }
    public List<SelectedSessionSlotDto> SelectedSessionSlots { get; set; } = new();
    public List<EnrollmentRequestGroupMemberDto> GroupMembers { get; set; } = new();
    public List<EnrollmentRequestProposedSessionDto> ProposedSessions { get; set; } = new();
    public DateOnly PreferredStartDate { get; set; }
    public DateOnly PreferredEndDate { get; set; }
    /// <summary>Concrete schedule dates for this request (computed on read).</summary>
    public List<ProposedScheduleSlotDto> ProposedScheduleDates { get; set; } = new();

    /// <summary>True when the caller is the request owner (RequestedByUserId).</summary>
    public bool IsOwner { get; set; }

    /// <summary>Individual or Group from course session type / enrollment.</summary>
    public EnrollmentKind Kind { get; set; }

    /// <summary>Owner may pay full AmountDue when enrollment is PendingPayment.</summary>
    public bool CanPay { get; set; }

    /// <summary>Owner may cancel pending Invited members while enrollment does not exist yet.</summary>
    public bool CanCancelInvite { get; set; }

    /// <summary>Owner may cancel the whole request before pay (and linked PendingPayment enrollment).</summary>
    public bool CanCancel { get; set; }

    /// <summary>Student ids the viewer may Accept/Reject (self and/or guardian children).</summary>
    public List<int> ActionableMemberStudentIds { get; set; } = new();

    public List<int> ViewerStudentIds { get; set; } = new();

    public int? EnrollmentId { get; set; }
    public EnrollmentStatus? EnrollmentStatus { get; set; }
    public decimal? AmountDue { get; set; }
    public DateTime? PaymentDeadline { get; set; }
    /// <summary>Any participant id — use with single-payer pay endpoint.</summary>
    public int? PayParticipantId { get; set; }

    /// <summary>True when this request's package can still use the learner's unused free trial (pre-pay).</summary>
    public bool IsFreeTrialEligible { get; set; }
    /// <summary>First-session credit when eligible; otherwise 0.</summary>
    public decimal FreeSessionCredit { get; set; }
}

/// <summary>
/// My enrollment list item (unified — individual or group).
/// </summary>
public class EnrollmentListItemDto
{
    /// <summary>
    /// <see cref="Enrollment"/> primary key.
    /// </summary>
    public int Id { get; set; }
    public int CourseId { get; set; }
    public string CourseTitle { get; set; } = default!;
    public string? CourseImageUrl { get; set; }
    public string? SubjectName { get; set; }
    public EnrollmentKind Kind { get; set; }
    public EnrollmentStatus EnrollmentStatus { get; set; }
    public DateTime ApprovedAt { get; set; }
    public string? TeacherDisplayName { get; set; }
    public int ParticipantCount { get; set; }
    public string? LeaderStudentName { get; set; }
    public int? SessionsCount { get; set; }

    /// <summary>Count of schedules with <c>Status == Completed</c>.</summary>
    public int? CompletedSessionsCount { get; set; }

    /// <summary>
    /// <c>completedSessionsCount / sessionsCount * 100</c> when <see cref="SessionsCount"/> is positive; otherwise null.
    /// </summary>
    public int? ProgressPercent { get; set; }

    public decimal AmountDue { get; set; }

    /// <summary>True when this enrollment used the student's lifetime free trial.</summary>
    public bool IsFreeTrial { get; set; }

    /// <summary>Gross package before free-session credit (equals AmountDue when not free trial).</summary>
    public decimal GrossPackageTotal { get; set; }

    /// <summary>First-session credit when IsFreeTrial; otherwise 0.</summary>
    public decimal FreeSessionCredit { get; set; }

    /// <summary>Resolved media URL for the approving teacher's profile picture.</summary>
    public string? TeacherImageUrl { get; set; }

    /// <summary>UTC start of the next actionable (InProgress / Scheduled) session.</summary>
    public DateTime? NextSessionAt { get; set; }

    /// <summary><see cref="CourseSchedule"/> id for <see cref="NextSessionAt"/>.</summary>
    public int? NextScheduleId { get; set; }

    /// <summary>True when any schedule on this enrollment has the teacher currently in the live room.</summary>
    public bool TeacherIsOnline { get; set; }

    /// <summary>Linked enrollment request id when this enrollment came from a course request (for list dedup).</summary>
    public int? EnrollmentRequestId { get; set; }

    /// <summary>Linked open session request id when this enrollment came from OSR.</summary>
    public int? SessionRequestId { get; set; }

    /// <summary>Enrollment origin: course request vs open session request.</summary>
    public EnrollmentSource Source { get; set; }

    /// <summary>
    /// Caller's owned students who are participants on this enrollment
    /// (self and/or guardian children — not the full group).
    /// </summary>
    public List<EnrollmentListStudentDto> EnrolledStudents { get; set; } = [];
}

/// <summary>Owned student visible on an enrollment list row.</summary>
public class EnrollmentListStudentDto
{
    public int StudentId { get; set; }
    public string FullName { get; set; } = string.Empty;
}

/// <summary>
/// A single participant in a unified enrollment (one row for individual, N rows for group).
/// </summary>
public class EnrollmentParticipantDto
{
    public int Id { get; set; }
    public int StudentId { get; set; }
    public string? StudentFullName { get; set; }
    public PaymentStatus PaymentStatus { get; set; }
    public DateTime? PaidAt { get; set; }
}

/// <summary>
/// One persisted schedule row for GET enrollment detail (student view),
/// including curriculum outline (units/lessons) for that session.
/// </summary>
public class EnrollmentSessionItemDto
{
    /// <summary>
    /// <see cref="CourseSchedule"/> id. Zero when the row is a course template
    /// session before schedules have been generated.
    /// </summary>
    public int ScheduleId { get; set; }

    public int SessionNumber { get; set; }

    public DateOnly? Date { get; set; }

    /// <summary>
    /// Session outline title from the enrollment request (<c>CourseRequestProposedSession</c>) or course template (<c>CourseSession</c>), when available.
    /// </summary>
    public string? Title { get; set; }

    public string? Description { get; set; }

    public string? Notes { get; set; }

    /// <summary>
    /// Weekly slot start time on <see cref="Date"/> (from teacher time slot). Null if availability/time slot was not loaded.
    /// </summary>
    public TimeSpan? StartTime { get; set; }

    /// <summary>
    /// Weekly slot end time on <see cref="Date"/> (from teacher time slot).
    /// </summary>
    public TimeSpan? EndTime { get; set; }

    public int DurationMinutes { get; set; }

    /// <summary>
    /// Derived from <c>StartedAt</c> → <c>EndedAt</c> once the session has actually run; null otherwise.
    /// </summary>
    public int? ActualDurationMinutes { get; set; }

    public ScheduleStatus? Status { get; set; }

    /// <summary>True when this is the lifetime free-trial first session (no teacher earning).</summary>
    public bool IsFreeSession { get; set; }

    /// <summary>
    /// True when enrollment is Active, status is Scheduled/InProgress, and current UTC lies within the session window on that date.
    /// </summary>
    public bool CanStart { get; set; }

    /// <summary>Same window as CanStart — Join CTA enabled only inside the session time range.</summary>
    public bool CanJoin { get; set; }

    public string? TeacherAttendanceStatus { get; set; }
    public DateTime? TeacherJoinedAt { get; set; }

    /// <summary>Primary unit name for teacher UI (first unit).</summary>
    public string? UnitName { get; set; }

    /// <summary>Primary lesson name for teacher UI (first lesson).</summary>
    public string? LessonName { get; set; }

    public string? AttendanceStatus { get; set; }
    public decimal? Rating { get; set; }
    public string? TeacherNote { get; set; }

    /// <summary>Per-participant attendance for group (and individual) enrollment session rows.</summary>
    public List<EnrollmentSessionParticipantAttendanceDto> ParticipantAttendances { get; set; } = new();

    /// <summary>
    /// True when session start UTC is still in the future (sequential date lock).
    /// Completed / InProgress / Cancelled are never locked. Template rows with no date are unlocked.
    /// </summary>
    public bool IsLocked { get; set; }

    /// <summary>When <see cref="IsLocked"/>, UTC datetime when the session unlocks; otherwise null.</summary>
    public DateTime? UnlockAt { get; set; }

    /// <summary>Content units / lessons covered in this session (culture-selected names).</summary>
    public List<EnrollmentSessionContentUnitDto> Units { get; set; } = new();

    public bool HasOpenComplaint { get; set; }
    public string? OpenComplaintStatus { get; set; }
    public int ComplaintCount { get; set; }
    public string? EarningLineStatus { get; set; }
}

/// <summary>One student attendance row on a teacher enrollment session item.</summary>
public class EnrollmentSessionParticipantAttendanceDto
{
    public int StudentId { get; set; }
    public string? StudentName { get; set; }
    public string Status { get; set; } = "Pending";
    public DateTime? JoinedAt { get; set; }
    public decimal? Rating { get; set; }
}

/// <summary>
/// Content unit or lesson on an enrollment session (student response).
/// </summary>
public class EnrollmentSessionContentUnitDto
{
    public int Id { get; set; }
    public int? ContentUnitId { get; set; }
    public string? ContentUnitName { get; set; }
    public int? LessonId { get; set; }
    public string? LessonName { get; set; }
}

/// <summary>
/// My enrollment detail (enrollment + localized course meta + sessions).
/// </summary>
public class EnrollmentDetailDto
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public string CourseTitle { get; set; } = default!;
    public string? CourseDescription { get; set; }
    /// <summary>Course package total (not hourly).</summary>
    public decimal CoursePrice { get; set; }
    public EnrollmentKind Kind { get; set; }
    public int? LeaderStudentId { get; set; }
    public EnrollmentStatus EnrollmentStatus { get; set; }
    public DateTime ApprovedAt { get; set; }
    public DateTime? ActivatedAt { get; set; }
    public string? TeacherDisplayName { get; set; }
    public int TeachingModeId { get; set; }
    /// <summary>Legacy English name; prefer <see cref="TeachingModeName"/>.</summary>
    public string? TeachingModeNameEn { get; set; }
    /// <summary>Culture-selected teaching mode name.</summary>
    public string? TeachingModeName { get; set; }
    public int SessionTypeId { get; set; }
    /// <summary>Legacy English name; prefer <see cref="SessionTypeName"/>.</summary>
    public string? SessionTypeNameEn { get; set; }
    /// <summary>Culture-selected session type name.</summary>
    public string? SessionTypeName { get; set; }
    public string? SessionTypeCode { get; set; }

    public string? DomainName { get; set; }
    public string? SubjectName { get; set; }
    public string? CurriculumName { get; set; }
    public string? LevelName { get; set; }
    public string? GradeName { get; set; }
    public bool IsFlexible { get; set; }
    public int? SessionsCount { get; set; }

    /// <summary>Count of schedules with <c>Status == Completed</c>.</summary>
    public int? CompletedSessionsCount { get; set; }

    /// <summary>
    /// <c>completedSessionsCount / sessionsCount * 100</c> when <see cref="SessionsCount"/> is positive; otherwise null.
    /// </summary>
    public int? ProgressPercent { get; set; }

    /// <summary>
    /// Participants in this enrollment. One row for Individual; N rows for Group.
    /// </summary>
    public List<EnrollmentParticipantDto> Participants { get; set; } = new();

    /// <summary>
    /// Scheduled sessions (calendar + curriculum units). Falls back to course
    /// template sessions when schedules are not generated yet.
    /// </summary>
    public List<EnrollmentSessionItemDto> Sessions { get; set; } = new();

    /// <summary>True when the caller is the enrollment owner (OwnerUserId or legacy request owner).</summary>
    public bool IsOwner { get; set; }

    /// <summary>Owner may pay full AmountDue when enrollment is PendingPayment.</summary>
    public bool CanPay { get; set; }

    /// <summary>Owner may cancel while enrollment is PendingPayment.</summary>
    public bool CanCancel { get; set; }

    public decimal AmountDue { get; set; }
    public DateTime? PaymentDeadline { get; set; }

    /// <summary>True when this enrollment used the student's lifetime free trial.</summary>
    public bool IsFreeTrial { get; set; }

    /// <summary>Gross package before free-session credit (equals AmountDue when not free trial).</summary>
    public decimal GrossPackageTotal { get; set; }

    /// <summary>First-session credit when IsFreeTrial; otherwise 0.</summary>
    public decimal FreeSessionCredit { get; set; }

    /// <summary>Any pending participant id — use with single-payer pay endpoint.</summary>
    public int? PayParticipantId { get; set; }

    // ─── Open Group cohort status (defaults safe for individual/invitation-group) ───

    /// <summary>True when this enrollment belongs to an Open Group course.</summary>
    public bool IsOpenGroup { get; set; }

    /// <summary>Cohort formation state: 0 NotApplicable, 1 Forming, 2 Confirmed, 3 Cancelled.</summary>
    public GroupFormationStatus GroupFormationStatus { get; set; }

    /// <summary>Minimum paid enrollments needed to confirm the cohort.</summary>
    public int? CohortMinStudents { get; set; }

    /// <summary>Paid enrollments so far in the cohort.</summary>
    public int CohortPaidCount { get; set; }

    /// <summary>Remaining paid enrollments needed to confirm (0 once confirmed).</summary>
    public int CohortNeededCount { get; set; }

    /// <summary>Registration cutoff for the cohort.</summary>
    public DateTime? CohortRegistrationDeadline { get; set; }
}

/// <summary>
/// Result of POST Individual enrollment (no CourseEnrollmentRequest).
/// </summary>
public class CreateIndividualEnrollmentResultDto
{
    public int Id { get; set; }
    public EnrollmentStatus EnrollmentStatus { get; set; }
    public decimal AmountDue { get; set; }
    public DateTime? PaymentDeadline { get; set; }
    public int? PayParticipantId { get; set; }
    public bool CanPay { get; set; }
    /// <summary>True when this create consumed the student's free trial.</summary>
    public bool IsFreeTrial { get; set; }
    public string CourseTitle { get; set; } = default!;
}

/// <summary>
/// Minimal student info for group enrollment search results.
/// </summary>
public class StudentSearchResultDto
{
    public int StudentId { get; set; }
    public string FullName { get; set; } = default!;
}

/// <summary>
/// Invitation inbox item (course enrollment request or open session request).
/// Invitee rows: all invite statuses for adult self or guardian children; <see cref="ParentStatus"/> set.
/// Owner rows: one per sent request (any invite/request status) with <see cref="IsOwner"/>.
/// Child accounts never see invites to themselves.
/// </summary>
public class StudentInvitationListItemDto
{
    /// <summary><c>EnrollmentRequest</c> or <c>OpenSessionRequest</c>.</summary>
    public string Source { get; set; } = "EnrollmentRequest";

    public int InvitationId { get; set; }

    /// <summary>
    /// Globally unique key for detail: <c>{source}-{invitationId}</c>
    /// (e.g. <c>EnrollmentRequest-901</c>, <c>OpenSessionRequest-44</c>).
    /// </summary>
    public string InvitationKey { get; set; } = string.Empty;
    public int? EnrollmentRequestId { get; set; }
    public int? OpenSessionRequestId { get; set; }

    public int? CourseId { get; set; }
    public string? CourseTitle { get; set; }
    public string? CourseImageUrl { get; set; }
    public string? TeacherDisplayName { get; set; }

    /// <summary>OSR display title (subject name).</summary>
    public string? TitleEn { get; set; }
    public string? TitleAr { get; set; }

    public int InvitedStudentId { get; set; }
    public string? InvitedStudentName { get; set; }
    public string? RequestedByUserName { get; set; }
    public DateTime CreatedAt { get; set; }
    /// <summary>Computed: CreatedAt + InviteResponseDeadlineHours.</summary>
    public DateTime RespondByUtc { get; set; }
    public GroupMemberConfirmationStatus? ConfirmationStatus { get; set; }

    /// <summary>True when this row is a request the caller sent (no Accept/Reject).</summary>
    public bool IsOwner { get; set; }

    /// <summary>Parent request status (badge). Set for invitee and owner rows.</summary>
    public string? ParentStatus { get; set; }

    /// <summary>
    /// True when the parent request is group / multi-student.
    /// When unset, clients may infer from counts / source.
    /// </summary>
    public bool IsGroup { get; set; }

    /// <summary>Total invitees on the parent request (Own excluded when available).</summary>
    public int? InvitedStudentCount { get; set; }

    /// <summary>
    /// How many of the caller's visible students are invitees on this parent.
    /// Used so collapsed inbox rows hide Accept when multiple owned invitees share a request.
    /// </summary>
    public int? ViewerInviteeCount { get; set; }
}

/// <summary>
/// Paginated invitation inbox (S1 course + S2 OSR): invitee rows (all statuses) plus owner sent rows.
/// </summary>
public class StudentInvitationListResultDto
{
    public List<StudentInvitationListItemDto> Items { get; set; } = new();
    public int TotalCount { get; set; }
}

/// <summary>
/// Unified invitation detail (course enrollment request or open session request).
/// </summary>
public class StudentInvitationDetailDto
{
    public const string SourceEnrollmentRequest = "EnrollmentRequest";
    public const string SourceOpenSessionRequest = "OpenSessionRequest";

    public static string FormatInvitationKey(string source, int invitationId)
        => $"{source}-{invitationId}";

    public static bool TryParseInvitationKey(string? key, out string source, out int invitationId)
    {
        source = string.Empty;
        invitationId = 0;
        if (string.IsNullOrWhiteSpace(key))
            return false;

        var trimmed = key.Trim();
        string? matchedSource = null;
        string? idPart = null;

        if (trimmed.StartsWith(SourceEnrollmentRequest + "-", StringComparison.OrdinalIgnoreCase))
        {
            matchedSource = SourceEnrollmentRequest;
            idPart = trimmed[(SourceEnrollmentRequest.Length + 1)..];
        }
        else if (trimmed.StartsWith(SourceOpenSessionRequest + "-", StringComparison.OrdinalIgnoreCase))
        {
            matchedSource = SourceOpenSessionRequest;
            idPart = trimmed[(SourceOpenSessionRequest.Length + 1)..];
        }

        if (matchedSource == null || !int.TryParse(idPart, out invitationId) || invitationId <= 0)
            return false;

        source = matchedSource;
        return true;
    }

    public string Source { get; set; } = SourceEnrollmentRequest;
    public int InvitationId { get; set; }
    public string InvitationKey { get; set; } = string.Empty;
    public int? EnrollmentRequestId { get; set; }
    public int? OpenSessionRequestId { get; set; }

    public int? CourseId { get; set; }
    public string? CourseTitle { get; set; }
    public string? CourseImageUrl { get; set; }
    public string? TeacherDisplayName { get; set; }
    public string? TitleEn { get; set; }
    public string? TitleAr { get; set; }
    public string? DomainName { get; set; }
    public string? SubjectName { get; set; }
    public string? TeachingModeName { get; set; }
    public string? RequestedByUserName { get; set; }
    public string? ParentStatus { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime RespondByUtc { get; set; }

    /// <summary>All members on the parent request (Own + Invited).</summary>
    public List<InvitationStudentItemDto> InvitedStudents { get; set; } = [];

    /// <summary>
    /// Caller's owned visible students (adult self and/or guardian children)
    /// that appear on this request as Own or Invited.
    /// </summary>
    public List<int> ViewerStudentIds { get; set; } = [];

    public List<InvitationSessionItemDto> Sessions { get; set; } = [];

    public bool IsOwner { get; set; }
    public bool CanRespond { get; set; }
    public List<int> ActionableStudentIds { get; set; } = [];
    public bool CanCancelInvite { get; set; }
    public List<int> CancelableInviteStudentIds { get; set; } = [];
    public bool CanCancel { get; set; }
    public bool CanPay { get; set; }
    public int? EnrollmentId { get; set; }
    public string? EnrollmentStatus { get; set; }
    public decimal? AmountDue { get; set; }
    public DateTime? PaymentDeadline { get; set; }
    public int? PayParticipantId { get; set; }

    /// <summary>True when the related package can still use the learner's unused free trial (pre-pay).</summary>
    public bool IsFreeTrialEligible { get; set; }
    /// <summary>First-session credit when eligible; otherwise 0.</summary>
    public decimal FreeSessionCredit { get; set; }

    public string? RespondPath { get; set; }
    public string? RespondAcceptDecision { get; set; }
    public string? RespondRejectDecision { get; set; }
}

public class InvitationStudentItemDto
{
    public int InvitationId { get; set; }
    public int StudentId { get; set; }
    public string? FullName { get; set; }
    /// <summary><c>Own</c> or <c>Invited</c>.</summary>
    public string MemberType { get; set; } = nameof(GroupMemberType.Invited);
    public string Status { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime RespondByUtc { get; set; }
    public DateTime? ConfirmedAt { get; set; }
    public int? ConfirmedByUserId { get; set; }
    public bool IsViewerOwned { get; set; }
}

public class InvitationSessionItemDto
{
    public int SequenceNumber { get; set; }
    public DateOnly? Date { get; set; }
    public int DurationMinutes { get; set; }
    public string? Title { get; set; }
    public string? Notes { get; set; }
    public int? TeacherAvailabilityId { get; set; }
    public int? TimeSlotId { get; set; }
    public string? TimeSlotLabelEn { get; set; }
    public string? TimeSlotLabelAr { get; set; }
    public TimeSpan? StartTime { get; set; }
    public TimeSpan? EndTime { get; set; }
    public List<InvitationSessionUnitDto> Units { get; set; } = [];
}

public class InvitationSessionUnitDto
{
    public int? ContentUnitId { get; set; }
    public string? ContentUnitNameEn { get; set; }
    public string? ContentUnitNameAr { get; set; }
    public int? LessonId { get; set; }
    public string? LessonNameEn { get; set; }
    public string? LessonNameAr { get; set; }
    public string? CustomUnitLabel { get; set; }
    public bool IncludesAllLessons { get; set; }
}