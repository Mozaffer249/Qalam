using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using Qalam.Core.Bases;
using Qalam.Core.Resources.Shared;
using Qalam.Data.DTOs.Course;
using Qalam.Data.Entity.Common.Enums;
using Qalam.Data.Entity.Course;
using Qalam.Data.Helpers;
using Qalam.Infrastructure.Abstracts;
using Qalam.Service.Abstracts;
using Qalam.Service.Implementations;
using Qalam.Service.Models.Pricing;

namespace Qalam.Core.Features.Student.Enrollments.Commands.CreateOpenGroupEnrollment;

public class CreateOpenGroupEnrollmentCommandHandler : ResponseHandler,
    IRequestHandler<CreateOpenGroupEnrollmentCommand, Response<CreateIndividualEnrollmentResultDto>>
{
    private readonly IStudentRepository _studentRepository;
    private readonly ICourseRepository _courseRepository;
    private readonly IEnrollmentRepository _enrollmentRepository;
    private readonly IGuardianRepository _guardianRepository;
    private readonly ICourseScheduleRepository _scheduleRepository;
    private readonly IStudentCoursePriceResolver _coursePriceResolver;
    private readonly IPricingSnapshotWriter _pricingSnapshotWriter;
    private readonly IPricingMarketResolver _marketResolver;
    private readonly IFreeSessionPolicyService _freeSessionPolicy;
    private readonly IGroupCourseFormationService _formationService;
    private readonly ITeacherRepository _teacherRepository;
    private readonly INotificationDispatcher _dispatcher;
    private readonly INotificationCopyFactory _copy;
    private readonly EnrollmentSettings _settings;
    private readonly ILrsDispatchService? _lrsDispatch;

    public CreateOpenGroupEnrollmentCommandHandler(
        IStudentRepository studentRepository,
        ICourseRepository courseRepository,
        IEnrollmentRepository enrollmentRepository,
        IGuardianRepository guardianRepository,
        ICourseScheduleRepository scheduleRepository,
        IStudentCoursePriceResolver coursePriceResolver,
        IPricingSnapshotWriter pricingSnapshotWriter,
        IPricingMarketResolver marketResolver,
        IFreeSessionPolicyService freeSessionPolicy,
        IGroupCourseFormationService formationService,
        ITeacherRepository teacherRepository,
        INotificationDispatcher dispatcher,
        INotificationCopyFactory copy,
        IOptions<EnrollmentSettings> settings,
        IStringLocalizer<SharedResources> localizer,
        ILrsDispatchService? lrsDispatch = null) : base(localizer)
    {
        _studentRepository = studentRepository;
        _courseRepository = courseRepository;
        _enrollmentRepository = enrollmentRepository;
        _guardianRepository = guardianRepository;
        _scheduleRepository = scheduleRepository;
        _coursePriceResolver = coursePriceResolver;
        _pricingSnapshotWriter = pricingSnapshotWriter;
        _marketResolver = marketResolver;
        _freeSessionPolicy = freeSessionPolicy;
        _formationService = formationService;
        _teacherRepository = teacherRepository;
        _dispatcher = dispatcher;
        _copy = copy;
        _settings = settings.Value;
        _lrsDispatch = lrsDispatch;
    }

    public async Task<Response<CreateIndividualEnrollmentResultDto>> Handle(
        CreateOpenGroupEnrollmentCommand request,
        CancellationToken cancellationToken)
    {
        // Resolve the single learner (self or guardian's child).
        var ownedStudentIds = new HashSet<int>();
        var ownStudent = await _studentRepository.GetByUserIdAsync(request.UserId);
        if (ownStudent != null)
            ownedStudentIds.Add(ownStudent.Id);

        var guardian = await _guardianRepository.GetByUserIdAsync(request.UserId);
        if (guardian != null)
        {
            var children = await _studentRepository.GetChildrenByGuardianIdAsync(guardian.Id);
            foreach (var child in children)
                ownedStudentIds.Add(child.Id);
        }

        if (ownedStudentIds.Count == 0)
            return NotFound<CreateIndividualEnrollmentResultDto>("No student profile found for this user.");

        var studentIdsFromDto = (request.Data.StudentIds ?? new List<int>())
            .Where(id => id > 0).Distinct().ToList();

        int studentId;
        if (studentIdsFromDto.Count == 0)
        {
            if (ownStudent == null)
                return BadRequest<CreateIndividualEnrollmentResultDto>(
                    "Specify a studentId for the learner to enroll.");
            studentId = ownStudent.Id;
        }
        else if (studentIdsFromDto.Count == 1)
        {
            studentId = studentIdsFromDto[0];
            if (!ownedStudentIds.Contains(studentId))
                return BadRequest<CreateIndividualEnrollmentResultDto>(
                    $"You are not authorized to enroll student {studentId}.");
        }
        else
        {
            return BadRequest<CreateIndividualEnrollmentResultDto>(
                "Open group enrollment requires exactly one student.");
        }

        var course = await _courseRepository.GetByIdWithDetailsAsync(request.CourseId);
        if (course == null)
            return BadRequest<CreateIndividualEnrollmentResultDto>("Course not found.");
        if (course.Status != CourseStatus.Published || !course.IsActive)
            return BadRequest<CreateIndividualEnrollmentResultDto>("Course is not available for enrollment.");
        if (!course.IsOpenGroup)
            return BadRequest<CreateIndividualEnrollmentResultDto>(
                "This endpoint is for Open Group courses only.");

        if (course.GroupFormationStatus == GroupFormationStatus.Cancelled)
            return BadRequest<CreateIndividualEnrollmentResultDto>("COHORT_CANCELLED");

        var now = DateTime.UtcNow;
        if (course.RegistrationDeadline.HasValue && course.RegistrationDeadline.Value <= now)
            return BadRequest<CreateIndividualEnrollmentResultDto>("REGISTRATION_DEADLINE_PASSED");

        // Reject a second enrollment for the same learner on this cohort.
        var alreadyEnrolled = await _enrollmentRepository.GetTableNoTracking()
            .AnyAsync(e => e.CourseId == course.Id
                           && e.Kind == EnrollmentKind.OpenGroup
                           && e.EnrollmentStatus != EnrollmentStatus.Cancelled
                           && e.Participants.Any(p => p.StudentId == studentId),
                cancellationToken);
        if (alreadyEnrolled)
            return BadRequest<CreateIndividualEnrollmentResultDto>(
                "This student is already enrolled in this course.");

        var totalMinutes = FixedCourseTotalMinutes(course);
        if (totalMinutes <= 0)
            return BadRequest<CreateIndividualEnrollmentResultDto>("Total duration must be greater than zero.");

        var grossAmountDue = await _coursePriceResolver.ResolveCourseTotalPriceAsync(
            course, request.UserId, cancellationToken);

        var sessionCount = course.Sessions?.Count ?? 0;
        var applyFreeTrial = _freeSessionPolicy.IsEligiblePackage(isGroup: true, sessionCount)
            && await _freeSessionPolicy.IsStudentEligibleForFreeTrialAsync(studentId, cancellationToken);
        var firstSessionMinutes = ResolveFirstSessionMinutes(course);

        var amountDue = grossAmountDue;
        var isFree = amountDue <= 0;

        var enrollment = new Enrollment
        {
            Source = EnrollmentSource.CourseRequest,
            CourseId = course.Id,
            Kind = EnrollmentKind.OpenGroup,
            LeaderStudentId = null,
            ApprovedByTeacherId = course.TeacherId,
            ApprovedAt = now,
            PaymentDeadline = isFree ? null : now.AddHours(_settings.PaymentDeadlineHours),
            EnrollmentStatus = isFree ? EnrollmentStatus.Active : EnrollmentStatus.PendingPayment,
            ActivatedAt = isFree ? now : null,
            AmountDue = amountDue,
            IsFreeTrial = applyFreeTrial,
            OwnerUserId = request.UserId,
            Participants =
            [
                new EnrollmentParticipant
                {
                    StudentId = studentId,
                    PaymentStatus = isFree ? PaymentStatus.Succeeded : PaymentStatus.Pending,
                    PaidAt = isFree ? now : null
                }
            ]
        };

        var domainId = course.TeacherSubject?.Subject?.DomainId ?? course.DomainId;

        // Cohort sessions are needed when the enrollment activates without a payment (free / free-trial-to-zero).
        var cohortSessions = await _courseRepository.GetGroupSessionsAsync(course.Id, cancellationToken);

        var transaction = await _enrollmentRepository.BeginTransactionAsync();
        try
        {
            // Serialize capacity check against concurrent enrolls on this cohort.
            await _scheduleRepository.AcquireCourseCapacityLockAsync(course.Id, cancellationToken);

            if (course.MaxStudents.HasValue)
            {
                var (paid, pending) = await _courseRepository.GetOpenGroupEnrollmentCountsAsync(course.Id, cancellationToken);
                if (paid + pending >= course.MaxStudents.Value)
                {
                    await _enrollmentRepository.RollBackAsync();
                    return BadRequest<CreateIndividualEnrollmentResultDto>("COURSE_FULL");
                }
            }

            if (isFree)
                AddSchedulesFromCohort(enrollment, cohortSessions);

            await _enrollmentRepository.AddAsync(enrollment);
            await _enrollmentRepository.SaveChangesAsync();

            if (domainId > 0 && totalMinutes > 0)
            {
                var market = await _marketResolver.ResolveForUserAsync(request.UserId, cancellationToken);
                var snapshot = await _pricingSnapshotWriter.CreateAndSaveAsync(new CreatePricingSnapshotRequest
                {
                    Context = PricingSnapshotContext.Enrollment,
                    ContextEntityId = enrollment.Id,
                    DomainId = domainId,
                    SessionTypeCode = course.SessionType?.Code ?? "group",
                    MarketCode = market.MarketCode,
                    TotalMinutes = totalMinutes,
                    TeacherId = course.TeacherId
                }, cancellationToken);

                enrollment.PricingSnapshotId = snapshot.Id;

                if (applyFreeTrial)
                {
                    var (due, _) = FreeSessionPolicyService.ApplyFreeTrialToSnapshot(
                        snapshot,
                        grossAmountDue > 0 ? grossAmountDue : snapshot.TotalPrice,
                        firstSessionMinutes);
                    amountDue = due;
                    enrollment.AmountDue = due;

                    if (due <= 0 && enrollment.EnrollmentStatus == EnrollmentStatus.PendingPayment)
                    {
                        enrollment.EnrollmentStatus = EnrollmentStatus.Active;
                        enrollment.ActivatedAt = now;
                        enrollment.PaymentDeadline = null;
                        foreach (var p in enrollment.Participants)
                        {
                            p.PaymentStatus = PaymentStatus.Succeeded;
                            p.PaidAt = now;
                        }
                        if (enrollment.CourseSchedules.Count == 0)
                            AddSchedulesFromCohort(enrollment, cohortSessions);
                        isFree = true;
                    }
                }

                await _enrollmentRepository.UpdateAsync(enrollment);
                await _enrollmentRepository.SaveChangesAsync();
            }

            if (applyFreeTrial)
            {
                await _freeSessionPolicy.ReserveStudentFreeTrialAsync(
                    studentId,
                    enrollment,
                    FreeTrialConsumptionSource.CourseEnrollment,
                    course.TeacherId,
                    domainId,
                    cancellationToken: cancellationToken);
            }

            await _enrollmentRepository.CommitAsync();
        }
        catch
        {
            await _enrollmentRepository.RollBackAsync();
            throw;
        }

        // Free (or zero-after-free-trial) activations count toward the minimum immediately.
        if (enrollment.EnrollmentStatus == EnrollmentStatus.Active)
        {
            if (_lrsDispatch != null)
            {
                try { await _lrsDispatch.DispatchEnrollmentActivatedAsync(enrollment, cancellationToken); }
                catch { /* best-effort */ }
            }

            try { await _formationService.TryConfirmAsync(course.Id, cancellationToken); }
            catch { /* best-effort; the periodic sweep is the backstop */ }
        }

        var payParticipantId = enrollment.Participants.FirstOrDefault()?.Id;
        var canPay = enrollment.AmountDue > 0
                     && enrollment.EnrollmentStatus == EnrollmentStatus.PendingPayment
                     && payParticipantId.HasValue;

        var teacherUserIds = await _teacherRepository.GetUserIdsByTeacherIdsAsync(new[] { course.TeacherId }, cancellationToken);
        if (teacherUserIds.TryGetValue(course.TeacherId, out var teacherUserId))
        {
            await _dispatcher.NotifyAsync(
                new[] { teacherUserId },
                _copy.EnrollmentCreated(enrollment.Id, studentName: null, courseTitle: course.Title),
                cancellationToken);
        }

        return Success(entity: new CreateIndividualEnrollmentResultDto
        {
            Id = enrollment.Id,
            EnrollmentStatus = enrollment.EnrollmentStatus,
            AmountDue = enrollment.AmountDue,
            PaymentDeadline = enrollment.PaymentDeadline,
            PayParticipantId = canPay ? payParticipantId : null,
            CanPay = canPay,
            IsFreeTrial = applyFreeTrial,
            CourseTitle = course.Title
        });
    }

    /// <summary>
    /// Clones per-student schedule rows from the fixed cohort sessions. Shared with the paid path
    /// (PaymentConfirmationService) — both copy Date/StartTime-derived fields and link back to the
    /// cohort session via CourseGroupSessionId.
    /// </summary>
    private static void AddSchedulesFromCohort(Enrollment enrollment, List<CourseGroupSession> cohort)
    {
        foreach (var gs in cohort)
        {
            enrollment.CourseSchedules.Add(new CourseSchedule
            {
                CourseGroupSessionId = gs.Id,
                CourseSessionId = gs.CourseSessionId,
                Date = gs.Date,
                TeacherAvailabilityId = null,
                DurationMinutes = gs.DurationMinutes,
                TeachingModeId = gs.TeachingModeId,
                LocationId = gs.LocationId,
                Status = ScheduleStatus.Scheduled
            });
        }
    }

    private static int ResolveFirstSessionMinutes(Course course)
    {
        var first = course.Sessions?.OrderBy(s => s.SessionNumber).FirstOrDefault();
        if (first != null && first.DurationMinutes > 0)
            return first.DurationMinutes;
        if (course.SessionDurationMinutes is > 0)
            return course.SessionDurationMinutes.Value;
        return 60;
    }

    private static int FixedCourseTotalMinutes(Course course)
    {
        var sessionCountNav = course.Sessions?.Count ?? 0;
        var sumSessions = sessionCountNav > 0 ? course.Sessions!.Sum(s => s.DurationMinutes) : 0;
        var countForUniform = course.SessionsCount ?? sessionCountNav;
        var uniformProduct = countForUniform * (course.SessionDurationMinutes ?? 0);
        return sumSessions > 0 ? sumSessions : uniformProduct;
    }
}
