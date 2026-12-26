using MediatR;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using Qalam.Core.Bases;
using Qalam.Core.Resources.Shared;
using Qalam.Data.Entity.Common.Enums;
using Qalam.Data.Helpers;
using Qalam.Infrastructure.Abstracts;
using Qalam.Service.Abstracts;

namespace Qalam.Core.Features.Teacher.Sessions.Commands.StartMySession;

public class StartMySessionCommandHandler : ResponseHandler,
    IRequestHandler<StartMySessionCommand, Response<string>>
{
    private readonly ITeacherRepository _teacherRepository;
    private readonly ICourseScheduleRepository _scheduleRepository;
    private readonly IStudentRepository _studentRepository;
    private readonly INotificationDispatcher _dispatcher;
    private readonly INotificationCopyFactory _copy;
    private readonly SessionSettings _sessionSettings;

    public StartMySessionCommandHandler(
        ITeacherRepository teacherRepository,
        ICourseScheduleRepository scheduleRepository,
        IStudentRepository studentRepository,
        INotificationDispatcher dispatcher,
        INotificationCopyFactory copy,
        IOptions<SessionSettings> sessionSettings,
        IStringLocalizer<SharedResources> localizer) : base(localizer)
    {
        _teacherRepository = teacherRepository;
        _scheduleRepository = scheduleRepository;
        _studentRepository = studentRepository;
        _dispatcher = dispatcher;
        _copy = copy;
        _sessionSettings = sessionSettings.Value;
    }

    public async Task<Response<string>> Handle(StartMySessionCommand request, CancellationToken cancellationToken)
    {
        var teacher = await _teacherRepository.GetByUserIdAsync(request.UserId);
        if (teacher == null)
            return NotFound<string>("Teacher profile not found.");

        var schedule = await _scheduleRepository.GetByIdForLifecycleAsync(request.Id, cancellationToken);
        if (schedule == null)
            return NotFound<string>("Session not found.");

        if (!TeacherSessionCommandHelpers.TeacherOwnsSchedule(schedule, teacher.Id))
            return Forbidden<string>("This session does not belong to you.");

        if (schedule.Status == ScheduleStatus.InProgress)
            return Success(entity: "Session already in progress.");

        if (schedule.Status != ScheduleStatus.Scheduled)
            return BadRequest<string>($"Cannot start a session in status {schedule.Status}.");

        if (!TeacherSessionCommandHelpers.CanStartSessionUtc(
                schedule, DateTime.UtcNow, _sessionSettings.EnforceJoinWindow))
            return BadRequest<string>("Session can only be started during its scheduled time window.");

        schedule.Status = ScheduleStatus.InProgress;
        schedule.StartedAt = DateTime.UtcNow;
        await _scheduleRepository.SaveChangesAsync();

        if (schedule.Enrollment?.Participants is { Count: > 0 } participants)
        {
            var studentIds = participants.Select(p => p.StudentId).ToList();
            var recipients = await _studentRepository.GetOwnerUserIdsForStudentsAsync(studentIds, cancellationToken);
            if (recipients.Count > 0)
            {
                await _dispatcher.NotifyAsync(
                    recipients,
                    _copy.SessionStarted(schedule.Id, schedule.Enrollment?.Course?.Title),
                    cancellationToken);
            }
        }

        return Success(entity: "Session started.");
    }
}
