
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Qalam.Api.Base;
using Qalam.Core.Features.Student.Availability.Queries.GetTeacherAvailabilityByRange;
using Qalam.Core.Features.Student.CourseCatalog.Queries.GetPublishedCourseById;
using Qalam.Core.Features.Student.CourseCatalog.Queries.GetPublishedCoursesList;
using Qalam.Core.Features.Student.CourseCatalog.Queries.GetRecommendedCourses;
using Qalam.Core.Features.Student.EnrollmentRequests.Commands.RequestCourseEnrollment;
using Qalam.Core.Features.Student.EnrollmentRequests.Commands.CancelEnrollmentRequest;
using Qalam.Core.Features.Student.EnrollmentRequests.Queries.GetMyEnrollmentRequestById;
using Qalam.Core.Features.Student.EnrollmentRequests.Queries.GetMyEnrollmentRequests;
using Qalam.Core.Features.Student.EnrollmentRequests.Queries.GetMyInvitationById;
using Qalam.Core.Features.Student.EnrollmentRequests.Queries.GetMyInvitations;
using Qalam.Core.Features.Student.EnrollmentRequests.Queries.SearchStudentsForGroup;
using Qalam.Core.Features.Student.Enrollments.Commands.CancelEnrollment;
using Qalam.Core.Features.Student.Enrollments.Commands.CreateIndividualEnrollment;
using Qalam.Core.Features.Student.Enrollments.Commands.CreateOpenGroupEnrollment;
using Qalam.Core.Features.Student.Enrollments.Queries.CancellationPolicy;
using Qalam.Core.Features.Student.Enrollments.Queries.GetMyEnrollmentById;
using Qalam.Core.Features.Student.Enrollments.Queries.GetMyEnrollments;
using Qalam.Core.Features.Student.Queries.SearchStudents;
using Qalam.Core.Features.Student.Queries.GetMyChildren;
using Qalam.Core.Features.Student.Queries.GetChildFile;
using Qalam.Core.Features.Student.Commands.UpdateChild;
using Qalam.Core.Features.Student.Commands.UpdateChildProfilePicture;
using Qalam.Data.AppMetaData;
using Qalam.Data.DTOs.Course;
using Qalam.Data.DTOs.Policy;
using Qalam.Data.DTOs.Student;
using Qalam.Data.DTOs.Teacher;

namespace Qalam.Api.Controllers.Student;

/// <summary>
/// Student course catalog, enrollment requests, and my enrollments.
/// </summary>
[Authorize(Roles = Roles.Student + "," + Roles.Guardian)]
[ApiController]
public class StudentCourseController : AppControllerBase
{
    /// <summary>
    /// Get paginated list of published courses (catalog). 
    /// Students browse for themselves. Guardians can specify StudentId to browse for a specific child.
    /// When student profile (DomainId, CurriculumId, LevelId, GradeId) is set, results are filtered to compatible courses; query params override.
    /// </summary>
    /// <remarks>
    /// GET Api/V1/Student/Courses?PageNumber=1&amp;PageSize=10&amp;StudentId=5&amp;DomainId=1&amp;SubjectId=3
    /// 
    /// - **StudentId** (optional): For guardians browsing on behalf of a child
    /// - **DomainId, CurriculumId, LevelId, GradeId** (optional): Override student's profile filters
    /// - **SubjectId, TeachingModeId** (optional): Additional filters
    /// </remarks>
    [HttpGet(Router.StudentCourses)]
    [ProducesResponseType(typeof(List<CourseCatalogIndexItemDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPublishedCourses([FromQuery] GetPublishedCoursesListQuery query)
    {
        return NewResult(await Mediator.Send(query));
    }

    /// <summary>
    /// Get 4 recommended published courses for a specific student (domain-based).
    /// Requester must own the student (self) or be the student's guardian.
    /// </summary>
    /// <remarks>
    /// GET Api/V1/Student/Courses/Recommended
    /// GET Api/V1/Student/Courses/Recommended?StudentId=5
    ///
    /// When StudentId is omitted, the server uses the authenticated user's linked student profile.
    /// Guardians without a student profile must pass an explicit child StudentId.
    /// </remarks>
    [HttpGet(Router.StudentRecommendedCourses)]
    [ProducesResponseType(typeof(List<CourseCatalogItemDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetRecommendedCourses([FromQuery] GetRecommendedCoursesQuery query)
    {
        return NewResult(await Mediator.Send(query));
    }

    /// <summary>
    /// Get a published course by ID.
    /// </summary>
    /// <remarks>
    /// GET Api/V1/Student/Courses/{id}
    ///
    /// Returns the full course detail including `sessions[]` (ordered by `sessionNumber` ascending). For flexible courses `sessions` is empty and `sessionsCount` is null.
    /// </remarks>
    [HttpGet(Router.StudentCourseById)]
    [ProducesResponseType(typeof(CourseCatalogDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetPublishedCourseById(int id)
    {
        var query = new GetPublishedCourseByIdQuery { Id = id };
        return NewResult(await Mediator.Send(query));
    }

    /// <summary>
    /// Get list of my children (for guardians to select when browsing courses).
    /// </summary>
    /// <remarks>GET Api/V1/Student/MyChildren</remarks>
    [HttpGet(Router.StudentMyChildren)]
    [Authorize(Roles = Roles.Guardian)]
    [ProducesResponseType(typeof(List<ChildStudentDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetMyChildren()
    {
        return NewResult(await Mediator.Send(new GetMyChildrenQuery()));
    }

    /// <summary>
    /// Update a child profile owned by the authenticated guardian.
    /// </summary>
    /// <remarks>PUT Api/V1/Student/Children/{studentId}</remarks>
    [HttpPut(Router.StudentChildById)]
    [Authorize(Roles = Roles.Guardian)]
    [ProducesResponseType(typeof(ChildStudentDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateChild(int studentId, [FromBody] UpdateChildDto child)
    {
        return NewResult(await Mediator.Send(new UpdateChildCommand
        {
            StudentId = studentId,
            Child = child,
        }));
    }

    /// <summary>
    /// Upload or replace a child profile picture (queued to OSS; previous object deleted on success).
    /// </summary>
    /// <remarks>PUT Api/V1/Student/Children/{studentId}/ProfilePicture — multipart form field <c>file</c>.</remarks>
    [HttpPut(Router.StudentChildProfilePicture)]
    [Authorize(Roles = Roles.Guardian)]
    [ProducesResponseType(typeof(ChildStudentDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateChildProfilePicture(int studentId, IFormFile file)
    {
        return NewResult(await Mediator.Send(new UpdateChildProfilePictureCommand
        {
            StudentId = studentId,
            File = file,
        }));
    }

    /// <summary>
    /// Composite child file: attendance aggregates, upcoming sessions, and documents (empty for now).
    /// </summary>
    /// <remarks>
    /// GET Api/V1/Student/Children/{studentId}/File?upcomingTake=5
    /// Identity/stats from MyChildren stay on the list; this adds what the list lacks.
    /// </remarks>
    [HttpGet(Router.StudentChildFile)]
    [Authorize(Roles = Roles.Guardian)]
    [ProducesResponseType(typeof(ChildFileDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetChildFile(int studentId, [FromQuery] int upcomingTake = 5)
    {
        return NewResult(await Mediator.Send(new GetChildFileQuery
        {
            StudentId = studentId,
            UpcomingTake = upcomingTake,
        }));
    }

    /// <summary>
    /// Request enrollment in a course (self, children, and/or invited students).
    /// </summary>
    /// <remarks>
    /// POST Api/V1/Student/EnrollmentRequests
    ///
    /// Approval rule (driven by <c>Course.IsFlexible</c>):
    /// - **Fixed course** (`IsFlexible = false`) — sessions are pre-validated, so the request
    ///   **auto-approves on submit**. Individual: an `Enrollment` row in `PendingPayment` is created
    ///   immediately; the response carries `status = "Approved"`. Group: the request is `Approved`
    ///   but the `Enrollment` row is created only after the **last invitee responds**.
    /// - **Flexible course** (`IsFlexible = true`) — the student's proposed sessions need the
    ///   teacher's review. Response carries `status = "Pending"`; teacher approves via
    ///   POST `/Teacher/EnrollmentRequests/{id}/Approve`.
    ///
    /// Rules:
    /// - `data.courseId` is required.
    /// - `data.studentIds` — optional; omit or `[]` to enroll **only yourself** (server uses your linked student id).
    ///   Send explicit ids to enroll children only, or yourself plus children (all must be owned by the caller).
    /// - `data.invitedStudentIds` — students that will receive an invitation and must accept before being added to the group.
    /// - `data.selectedSessionSlots` — one row per course session: `sessionNumber`, `teacherAvailabilityId`, and `date`
    ///   (calendar cells from GET teacher availability by date range).
    /// - `data.proposedSessions` — required for flexible courses; rejected for fixed courses.
    ///   For flexible: each entry's `title`, `durationMinutes`, `notes` become the literal
    ///   `CourseSchedule` titles/durations once payment activates the enrollment.
    ///   `sessionNumber` is 1-based and unique within the array.
    ///
    /// Next step after success:
    /// - Fixed individual → call POST `/Student/Payments/Participants` with the participant id from the new enrollment.
    /// - Fixed group → wait for invitees to respond; once all responded, the request owner pays the full amount once.
    /// - Flexible → wait for teacher approval; when status flips to Approved, the request owner pays the full amount once.
    ///
    /// Sample request (fixed course, single student) — auto-approves:
    /// <code>
    /// {
    ///   "data": {
    ///     "courseId": 1,
    ///     "studentIds": [],
    ///     "invitedStudentIds": [],
    ///     "selectedSessionSlots": [
    ///       { "sessionNumber": 1, "teacherAvailabilityId": 26, "date": "2026-05-03" },
    ///       { "sessionNumber": 2, "teacherAvailabilityId": 27, "date": "2026-05-10" }
    ///     ],
    ///     "notes": "Prefers evening sessions.",
    ///     "proposedSessions": []
    ///   }
    /// }
    /// </code>
    ///
    /// Sample request (flexible course, group with invites):
    /// <code>
    /// {
    ///   "data": {
    ///     "courseId": 7,
    ///     "studentIds": [ 42 ],
    ///     "invitedStudentIds": [ 55, 61 ],
    ///     "selectedSessionSlots": [
    ///       { "sessionNumber": 1, "teacherAvailabilityId": 26, "date": "2026-05-03" },
    ///       { "sessionNumber": 2, "teacherAvailabilityId": 26, "date": "2026-05-10" },
    ///       { "sessionNumber": 3, "teacherAvailabilityId": 26, "date": "2026-05-17" }
    ///     ],
    ///     "notes": null,
    ///     "proposedSessions": [
    ///       { "sessionNumber": 1, "durationMinutes": 60, "title": "Kickoff",    "notes": null },
    ///       { "sessionNumber": 2, "durationMinutes": 60, "title": "Practice",   "notes": null },
    ///       { "sessionNumber": 3, "durationMinutes": 90, "title": "Assessment", "notes": "Final quiz." }
    ///     ]
    ///   }
    /// }
    /// </code>
    ///
    /// Sample response (fixed individual, auto-approved):
    /// <code>
    /// {
    ///   "data": {
    ///     "id": 123,
    ///     "courseId": 1,
    ///     "courseTitle": "Mathematics - Grade 10",
    ///     "status": "Approved",
    ///     "totalMinutes": 540,
    ///     "estimatedTotalPrice": 450.00,
    ///     "selectedSessionSlots": [
    ///       { "sessionNumber": 1, "teacherAvailabilityId": 26, "date": "2026-05-03" },
    ///       { "sessionNumber": 2, "teacherAvailabilityId": 27, "date": "2026-05-10" }
    ///     ],
    ///     "groupMembers": [
    ///       { "studentId": 42, "memberType": "Own", "confirmationStatus": "Confirmed", "confirmedAt": "2026-04-18T10:00:00Z" }
    ///     ],
    ///     "proposedSessions": []
    ///   },
    ///   "succeeded": true
    /// }
    /// </code>
    /// </remarks>
    [HttpPost(Router.StudentEnrollmentRequests)]
    [ProducesResponseType(typeof(EnrollmentRequestDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> RequestEnrollment([FromBody] RequestCourseEnrollmentCommand command)
    {
        return NewResult(await Mediator.Send(command));
    }

    /// <summary>
    /// Create an Individual Fixed enrollment directly (no CourseEnrollmentRequest).
    /// Group courses must use <see cref="RequestEnrollment"/>.
    /// </summary>
    [HttpPost(Router.StudentEnrollments)]
    [ProducesResponseType(typeof(CreateIndividualEnrollmentResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CreateIndividualEnrollment(
        [FromBody] CreateIndividualEnrollmentCommand command)
    {
        return NewResult(await Mediator.Send(command));
    }

    /// <summary>
    /// Enroll directly into an Open Group course (no invitations). Each student pays independently.
    /// Returns a PendingPayment enrollment (or Active when free); pay via Payments/Participants.
    /// </summary>
    /// <remarks>
    /// POST Api/V1/Student/Courses/{id}/Enroll
    ///
    /// Errors: COURSE_FULL (capacity reached), REGISTRATION_DEADLINE_PASSED, COHORT_CANCELLED.
    /// </remarks>
    [HttpPost(Router.StudentOpenGroupEnroll)]
    [ProducesResponseType(typeof(CreateIndividualEnrollmentResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> EnrollOpenGroup(
        int id,
        [FromBody] CreateOpenGroupEnrollmentCommand command)
    {
        command.CourseId = id;
        return NewResult(await Mediator.Send(command));
    }

    /// <summary>
    /// Get my enrollment requests (paginated).
    /// </summary>
    /// <remarks>
    /// GET Api/V1/Student/EnrollmentRequests?PageNumber=1&amp;PageSize=10
    ///
    /// `data` is a flat list of <see cref="EnrollmentRequestListItemDto"/>. Pagination metadata
    /// (`totalCount`, `pageNumber`, `pageSize`, `totalPages`, `hasPreviousPage`, `hasNextPage`) is returned in the top-level `meta` field.
    /// </remarks>
    [HttpGet(Router.StudentEnrollmentRequests)]
    [ProducesResponseType(typeof(List<EnrollmentRequestListItemDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyEnrollmentRequests([FromQuery] GetMyEnrollmentRequestsQuery query)
    {
        return NewResult(await Mediator.Send(query));
    }

    /// <summary>
    /// Get my enrollment request by ID.
    /// </summary>
    /// <remarks>GET Api/V1/Student/EnrollmentRequests/{id}</remarks>
    [HttpGet(Router.StudentEnrollmentRequestById)]
    [ProducesResponseType(typeof(EnrollmentRequestDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetMyEnrollmentRequestById(int id)
    {
        var query = new GetMyEnrollmentRequestByIdQuery { Id = id };
        return NewResult(await Mediator.Send(query));
    }

    /// <summary>
    /// Owner cancels an enrollment request before payment (and any linked PendingPayment enrollment).
    /// </summary>
    [HttpPost(Router.StudentEnrollmentRequestCancel)]
    [ProducesResponseType(typeof(string), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> CancelEnrollmentRequest(int id)
    {
        var command = new CancelEnrollmentRequestCommand { EnrollmentRequestId = id };
        return NewResult(await Mediator.Send(command));
    }

    /// <summary>
    /// Get my enrollments (paginated). Unified — covers both individual and group enrollments
    /// in one list; <c>kind</c> tells them apart.
    /// </summary>
    /// <remarks>
    /// GET Api/V1/Student/Enrollments?PageNumber=1&amp;PageSize=10
    /// Optional: Status=Active|PendingPayment|Completed|Cancelled
    ///
    /// Each row carries:
    /// - `id` — the <c>Enrollment</c> primary key (use for the detail endpoint and payment summary).
    /// - `kind` — `Individual` or `Group`.
    /// - `enrollmentStatus` — `PendingPayment` | `Active` | `Completed` | `Cancelled`.
    /// - `participantCount` — `1` for Individual, N for Group.
    /// - `leaderStudentName` — populated for Group, null for Individual.
    /// - `sessionsCount` — planned total from the course template.
    /// - `completedSessionsCount` — schedules with status Completed.
    /// - `progressPercent` — completed/sessionsCount * 100 when sessionsCount &gt; 0.
    /// - `teacherImageUrl` — resolved profile picture URL for the tutor.
    /// - `nextSessionAt` / `nextScheduleId` — next InProgress or Scheduled session (UTC).
    /// - `teacherIsOnline` — true when the teacher is currently in a live room for this enrollment.
    ///
    /// Group enrollments appear here for every member (participant rows track payment status;
    /// only the enrollment owner pays the full amount once).
    /// </remarks>
    [HttpGet(Router.StudentEnrollments)]
    [ProducesResponseType(typeof(List<EnrollmentListItemDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyEnrollments([FromQuery] GetMyEnrollmentsQuery query)
    {
        return NewResult(await Mediator.Send(query));
    }

    /// <summary>
    /// Get my enrollment by ID. Returns the unified shape with <c>participants[]</c> (length 1
    /// for Individual, N for Group) plus the generated session schedule.
    /// </summary>
    /// <remarks>
    /// GET Api/V1/Student/Enrollments/{id}
    ///
    /// Response highlights:
    /// - `kind` and `leaderStudentId` (null for Individual).
    /// - `participants[]` — each entry carries `id` (use as `participantId` in payment), `studentId`,
    ///   `studentFullName`, `paymentStatus`, `paidAt`.
    /// - `completedSessionsCount` / `progressPercent` — completed schedules vs planned `sessionsCount`.
    /// - `sessions[]` — saved `CourseSchedule` rows. Empty until the enrollment is `Active`
    ///   (i.e., all participants have paid). `canStart = true` only when enrollment is Active,
    ///   the schedule is `Scheduled`, and current UTC is within the time-slot window on the
    ///   session date.
    /// - Each session also has `isLocked` / `unlockAt` (sequential by session start UTC;
    ///   Completed / InProgress / Cancelled are never locked).
    /// </remarks>
    [HttpGet(Router.StudentEnrollmentById)]
    [ProducesResponseType(typeof(EnrollmentDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetMyEnrollmentById(int id)
    {
        var query = new GetMyEnrollmentByIdQuery { Id = id };
        return NewResult(await Mediator.Send(query));
    }

    /// <summary>
    /// Owner cancels PendingPayment, or Active before the first session (mock refund if paid).
    /// </summary>
    [HttpPost(Router.StudentEnrollmentCancel)]
    [ProducesResponseType(typeof(PolicyOutcomeDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> CancelEnrollment(int id)
    {
        var command = new CancelEnrollmentCommand { EnrollmentId = id };
        return NewResult(await Mediator.Send(command));
    }

    /// <summary>What cancelling this enrollment would refund (amount, fee, destination, explanation).</summary>
    /// <remarks>GET Api/V1/Student/Enrollments/{id}/Cancel/Preview</remarks>
    [HttpGet(Router.StudentEnrollmentCancelPreview)]
    [ProducesResponseType(typeof(PolicyPreviewDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> PreviewCancelEnrollment(int id)
        => NewResult(await Mediator.Send(new GetEnrollmentCancelPreviewQuery { EnrollmentId = id }));

    /// <summary>Plain-language cancellation &amp; refund policy locked for this enrollment.</summary>
    /// <remarks>GET Api/V1/Student/Enrollments/{id}/CancellationPolicy</remarks>
    [HttpGet(Router.StudentEnrollmentCancellationPolicy)]
    [ProducesResponseType(typeof(PolicySummaryDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetEnrollmentCancellationPolicy(int id)
        => NewResult(await Mediator.Send(new GetEnrollmentCancellationPolicyQuery { EnrollmentId = id }));

    /// <summary>
    /// Get pending invitations for the user's students (self + children).
    /// </summary>
    /// <remarks>GET Api/V1/Student/Invitations</remarks>
    [HttpGet(Router.StudentInvitations)]
    [ProducesResponseType(typeof(List<StudentInvitationListItemDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyInvitations([FromQuery] GetMyInvitationsQuery query)
    {
        return NewResult(await Mediator.Send(query));
    }

    /// <summary>
    /// Invitation detail for a course enrollment request or open session request.
    /// Expands to the parent request: all invitees, sessions with content units, and server-computed CTAs.
    /// </summary>
    /// <remarks>
    /// GET Api/V1/Student/Invitations/{invitationKey}
    ///
    /// <c>invitationKey</c> comes from the inbox list (e.g. <c>EnrollmentRequest-901</c>,
    /// <c>OpenSessionRequest-44</c>). Do not send a separate <c>source</c> query.
    /// </remarks>
    [HttpGet(Router.StudentInvitationById)]
    [ProducesResponseType(typeof(StudentInvitationDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetMyInvitationById(string invitationKey)
    {
        var query = new GetMyInvitationByIdQuery { InvitationKey = invitationKey };
        return NewResult(await Mediator.Send(query));
    }

    /// <summary>
    /// Search students by name or email for group enrollment.
    /// </summary>
    /// <remarks>GET Api/V1/Student/Students/Search?SearchTerm=ahmed&amp;MaxResults=20</remarks>
    [HttpGet(Router.StudentSearchForGroup)]
    [ProducesResponseType(typeof(List<StudentSearchResultDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> SearchStudentsForGroup([FromQuery] SearchStudentsForGroupQuery query)
    {
        return NewResult(await Mediator.Send(query));
    }

    /// <summary>
    /// Search students by name or email (partial match, paginated). Returns guardian info if linked.
    /// </summary>
    /// <remarks>GET Api/V1/Student/Search?searchTerm=ahmed&amp;pageNumber=1&amp;pageSize=10</remarks>
    [HttpGet(Router.StudentSearch)]
    [ProducesResponseType(typeof(List<StudentByEmailDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> SearchStudents([FromQuery] SearchStudentsQuery query)
    {
        return NewResult(await Mediator.Send(query));
    }

    /// <summary>
    /// Teacher availability for a date range — calendar-style view with per-date slot status.
    /// </summary>
    /// <remarks>
    /// GET Api/V1/Student/Teachers/{teacherId}/Availability?fromDate=2026-04-28&amp;toDate=2026-05-28
    ///
    /// Defaults: if `fromDate` is omitted it falls back to today; if `toDate` is omitted it
    /// falls back to fromDate + 30 days. The server caps the range at fromDate + 90 days.
    ///
    /// Each returned day lists the teacher's weekly slots that fall on that DayOfWeek, with
    /// their per-date status:
    /// - **Free** — bookable
    /// - **Booked** — a CourseSchedule already exists on this (date, slot)
    /// - **Blocked** — the teacher has a Blocked AvailabilityException on this (date, timeslot)
    ///
    /// Days where the teacher has no recurring availability are omitted.
    /// </remarks>
    [HttpGet(Router.StudentTeacherAvailability)]
    [ProducesResponseType(typeof(TeacherAvailabilityByWeekdayRangeDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetTeacherAvailabilityByRange(
        int teacherId,
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate)
    {
        var query = new GetTeacherAvailabilityByRangeQuery
        {
            TeacherId = teacherId,
            FromDate = fromDate,
            ToDate = toDate
        };
        return NewResult(await Mediator.Send(query));
    }
}
