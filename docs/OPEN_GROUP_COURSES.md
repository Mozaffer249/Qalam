# Open Group Courses

A third course mode alongside **Individual** and **invitation-based Group**. A teacher publishes a
course with a **fixed cohort schedule** (absolute date + time per session); **students browse and
enroll independently, each paying their own share**. The cohort **confirms** once a minimum number of
paid enrollments is reached, and **auto-cancels + refunds** if the registration deadline passes under
the minimum.

> Additive and backward compatible: individual and invitation-group flows are unchanged.
> `Course.IsOpenGroup` defaults false; `EnrollmentKind.OpenGroup` is a new value.

---

## Data model

| Entity | Change |
|--------|--------|
| `Course` | `IsOpenGroup`, `MinStudents`, `RegistrationDeadline`, `GroupFormationStatus` (NotApplicable/Forming/Confirmed/Cancelled), `ConfirmedAt`, `FormationCancelledAt`, `GroupSessions` nav |
| `CourseSession` | `ScheduledDate`, `StartTime`, `TeachingModeId`, `LocationId` (set only for open-group; the teacher-authored fixed schedule + content template) |
| `CourseGroupSession` (new) | Canonical **shared cohort session** — `Date`, `StartTime`, `DurationMinutes`, `TeachingModeId`, `LocationId`, `Status`, teacher-presence fields, LiveKit room anchor. One per teacher-defined session; links to the `CourseSession` template for content |
| `CourseSchedule` | `CourseGroupSessionId` (nullable); `TeacherAvailabilityId` **now nullable** (open-group rows have no availability slot) |
| `Enrollment` | `Kind = OpenGroup`, one per student, `LeaderStudentId = null`, single `EnrollmentParticipant` |

Each enrolled+paid student gets their own per-student `CourseSchedule` rows (so all existing
per-enrollment finance / LRS / attendance / complaint / refund machinery is untouched), each linked to
the shared `CourseGroupSession`. The teacher teaches one cohort session; the LiveKit room is keyed by
`CourseGroupSession.Id` (`LiveSessionRoomNames.ForGroupSession`) so teacher + all students meet in one
room.

Migration: `20261227154420_AddOpenGroupCourses`.

---

## Lifecycle

```
Teacher creates open-group course (Published)
   → GroupFormationStatus = Forming, CourseGroupSessions = PendingConfirmation
Student enrolls  → Enrollment PendingPayment (one per student)
Student pays     → Enrollment Active (+ per-student CourseSchedules from cohort sessions)
   → inline confirmation check
Paid count ≥ MinStudents  → GroupFormationStatus = Confirmed, cohort sessions → Scheduled
Registration deadline:
   • paid ≥ min → Confirmed (if not already)
   • paid < min → Cancelled: cohort sessions Cancelled, every enrollment Cancelled,
                  every PAID enrollment refunded (RefundService.RefundEnrollmentPaymentsAsync)
```

Confirmation/cancellation is handled by `IGroupCourseFormationService` (`TryConfirmAsync`,
`SettleAtDeadlineAsync`), called inline from `PaymentConfirmationService` after a successful payment and
from the periodic `GroupCourseLifecycleService` sweep (backstop + deadline settlement). All transitions
are idempotent.

Pre-confirmation a paid student is **Active but "awaiting confirmation"** — the cohort sessions stay
`PendingConfirmation` and do not start until the cohort confirms.

---

## Pricing

Per-student price reuses the existing engine: `IPricingEngine.EstimateAsync` with
`SessionTypeCode = "group"`, `TotalMinutes = Σ session durations`, the course domain + teacher. The
amount is snapshotted at enrollment create (`PricingSnapshotId`) and never recomputed. The lifetime
free-session credit applies per student.

---

## API

### Teacher — create / update
`POST /Api/V1/Teacher/TeacherCourse` and `PUT /Api/V1/Teacher/TeacherCourse/{id}` accept:

```jsonc
{
  "title": "...", "teacherSubjectId": 1, "teachingModeId": 1,
  "sessionTypeId": <group>,          // must be the "group" session type
  "isOpenGroup": true,
  "minStudents": 3,                  // >= 2 and <= maxStudents
  "maxStudents": 8,
  "registrationDeadline": "2027-01-05T00:00:00Z",   // must be in the future
  "sessions": [
    { "durationMinutes": 60, "scheduledDate": "2027-01-10", "startTime": "10:00:00",
      "teachingModeId": 1, "locationId": null, "title": "...", "units": [...] }
    // ScheduledDate + StartTime required on EVERY session for open-group
  ]
}
```
Validation errors (400): group type required, min/max rules, future deadline, per-session date/time
required. `IsOpenGroup` cannot be toggled after create (`OPEN_GROUP_MODE_LOCKED`); editing is blocked
once enrolled (`COURSE_EDIT_LOCKED_ENROLLMENTS`). The teacher `CourseDetailDto` returns
`groupFormationStatus`, `paidEnrollmentsCount`, `pendingEnrollmentsCount`, `availableSeats`, and the
per-session fixed schedule.

### Student — browse
`GET /Api/V1/Student/Courses/{id}` (`CourseCatalogDetailDto`) adds: `isOpenGroup`, `minStudents`,
`enrolledCount`, `availableSeats`, `registrationDeadline`, `groupFormationStatus`, `canEnroll`,
`enrollmentClosedReason` (`FULL` | `DEADLINE_PASSED` | `CANCELLED` | null), plus each session's
`scheduledDate` / `startTime`. Catalog list items carry the same cohort fields (counts are best-effort
on the list; the detail is authoritative).

### Student — enroll
`POST /Api/V1/Student/Courses/{id}/Enroll`
```jsonc
{ "data": { "studentIds": [<childId>] } }   // empty/omitted → self
```
Returns `CreateIndividualEnrollmentResultDto` (`id`, `enrollmentStatus`, `amountDue`,
`paymentDeadline`, `payParticipantId`, `canPay`). Errors (400): `COURSE_FULL`,
`REGISTRATION_DEADLINE_PASSED`, `COHORT_CANCELLED`, already enrolled. Capacity is serialized with a
`course-capacity:{id}` app-lock so seats cannot be oversold.

### Student — pay
Reuse `POST /Api/V1/Student/Payments/Participants` with the returned `payParticipantId`. On success the
enrollment activates, per-student schedules are generated from the cohort sessions, and the cohort
confirmation check runs.

Free courses / free-trial-to-zero activate immediately at enroll time.

---

## Student Flutter app (separate repo `qalam-1`) — implemented

Done in the working copy at `/Users/m/vscode_projects/qalam-1`:
- **Model**: `CourseDetailsData` gains `isOpenGroup`, `minStudents`, `enrolledCount`,
  `registrationDeadline`, `groupFormationStatus`, `canEnroll`, `enrollmentClosedReason`;
  `CourseSession` gains `scheduledDate` / `startTime`
  (`lib/features/courses/data/models/course_details_response.dart`).
- **API**: `ApiEndpoints.openGroupEnroll(courseId)` + `EnrollmentRepository.createOpenGroup(...)`
  (reuses the `CreateIndividualEnrollmentResult` shape).
- **Detail page** (`lib/features/courses/presentation/pages/course_details.dart`): an Open Group
  status card (formation status, enrolled/min, seats, deadline, fixed schedule) and a direct
  "Enroll" CTA that skips slot selection, calls `createOpenGroup`, and routes to the enrollment
  detail for payment. When `canEnroll == false` the CTA shows the mapped reason (full / deadline /
  cancelled).

Remaining mobile follow-ups:
- **Awaiting-confirmation banner** on the enrollment detail needs the backend enrollment-detail DTO
  to expose the cohort's `groupFormationStatus` (not yet surfaced there).
- Guardian **child picker** on the Open Group CTA (currently enrolls the signed-in student / self;
  the backend accepts one `studentId`).
- "Open Group" badge + seats on the discover **list** cards.

---

## Admin

Cohort state is visible through the existing admin enrollment/finance surfaces (enrollments carry
`Kind = OpenGroup` and link to the course; the cohort's formation status and refund batch use the
existing `RefundService` + refund list). No new payment/refund primitives were added.

---

## Not yet wired (follow-ups)

- **Teacher presence / session lifecycle fan-out**: auto-start/auto-complete currently operate on the
  per-student `CourseSchedule` rows. For a single-click cohort session the teacher presence + lifecycle
  should operate on `CourseGroupSession` and fan out to the child schedules. The shared LiveKit room is
  already in place; the presence fan-out and `SessionLifecycleService`/webhook routing on
  `CourseGroupSession` are the remaining pieces.
- **Reschedule** of a cohort session (operate on `CourseGroupSession`, fan out to children).
- Catalog **list** per-row `enrolledCount` (currently authoritative only on the detail).
