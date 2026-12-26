using MediatR;
using Microsoft.Extensions.Localization;
using Qalam.Core.Bases;
using Qalam.Core.Resources.Shared;
using Qalam.Data.Entity.Common.Enums;
using Qalam.Infrastructure.Abstracts;
using Qalam.Service.Abstracts;

namespace Qalam.Core.Features.Teacher.Sessions.Commands.CancelMySession;

public class CancelMySessionCommandHandler : ResponseHandler,
    IRequestHandler<CancelMySessionCommand, Response<string>>
{
    private readonly ITeacherRepository _teacherRepository;
    private readonly ICourseScheduleRepository _scheduleRepository;
    private readonly IStudentRepository _studentRepository;
    private readonly INotificationDispatcher _dispatcher;
    private readonly INotificationCopyFactory _copy;
    private readonly ISessionPolicyService? _sessionPolicy;

    public CancelMySessionCommandHandler(
        ITeacherRepository teacherRepository,
        ICourseScheduleRepository scheduleRepository,
        IStudentRepository studentRepository,
        INotificationDispatcher dispatcher,
        INotificationCopyFactory copy,
        IStringLocalizer<SharedResources> localizer,
        ISessionPolicyService? sessionPolicy = null) : base(localizer)
    {
        _teacherRepository = teacherRepository;
        _scheduleRepository = scheduleRepository;
        _studentRepository = studentRepository;
        _dispatcher = dispatcher;
        _copy = copy;
        _sessionPolicy = sessionPolicy;
    }

    public async Task<Response<string>> Handle(CancelMySessionCommand request, CancellationToken cancellationToken)
    {
        var teacher = await _teacherRepository.GetByUserIdAsync(request.UserId);
        if (teacher == null)
            return NotFound<string>("Teacher profile not found.");

        var schedule = await _scheduleRepository.GetByIdForLifecycleAsync(request.Id, cancellationToken);
        if (schedule == null)
            return NotFound<string>("Session not found.");

        if (!TeacherSessionCommandHelpers.TeacherOwnsSchedule(schedule, teacher.Id))
            return Forbidden<string>("This session does not belong to you.");

        if (schedule.Status is ScheduleStatus.Completed or ScheduleStatus.Cancelled or ScheduleStatus.Rescheduled)
            return BadRequest<string>($"Cannot cancel a session in status {schedule.Status}.");

        var policyCase = _sessionPolicy == null
            ? null
            : await _sessionPolicy.ApplyTeacherFaultAsync(
                schedule.Id,
                PolicyCaseKind.TeacherSessionCancel,
                ScheduleCancellationReason.TeacherCancel,
                new PolicyActor(request.UserId, "Teacher"),
                cancellationToken);

        if (policyCase == null)
        {
            schedule.Status = ScheduleStatus.Cancelled;
            schedule.CancellationReason = ScheduleCancellationReason.TeacherCancel;
            await _scheduleRepository.SaveChangesAsync();
        }

        if (schedule.Enrollment?.Participants is { Count: > 0 } participants)
        {
            var studentIds = participants.Select(p => p.StudentId).ToList();
            var recipients = await _studentRepository.GetOwnerUserIdsForStudentsAsync(studentIds, cancellationToken);
            if (recipients.Count > 0)
            {
                await _dispatcher.NotifyAsync(
                    recipients,
                    _copy.SessionCancelledByTeacher(schedule.Id, schedule.Enrollment?.Course?.Title, reason: null),
                    cancellationToken);
            }
        }

        return Success(entity: "Session cancelled.");
    }
}
