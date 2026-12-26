using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Qalam.Core.Bases;
using Qalam.Core.Resources.Shared;
using Qalam.Data.DTOs.Teacher;
using Qalam.Data.Entity.Common.Enums;
using Qalam.Data.Entity.Course;
using Qalam.Data.Helpers;
using Qalam.Infrastructure.Abstracts;
using Qalam.Service.Abstracts;

namespace Qalam.Core.Features.Teacher.Sessions.Commands.RescheduleMySession;

public class RescheduleMySessionCommandHandler : ResponseHandler,
    IRequestHandler<RescheduleMySessionCommand, Response<RescheduleMySessionResultDto>>
{
    private readonly ITeacherRepository _teacherRepository;
    private readonly ICourseScheduleRepository _scheduleRepository;
    private readonly ITeacherAvailabilityRepository _availabilityRepository;
    private readonly IStudentRepository _studentRepository;
    private readonly INotificationDispatcher _dispatcher;
    private readonly INotificationCopyFactory _copy;

    public RescheduleMySessionCommandHandler(
        ITeacherRepository teacherRepository,
        ICourseScheduleRepository scheduleRepository,
        ITeacherAvailabilityRepository availabilityRepository,
        IStudentRepository studentRepository,
        INotificationDispatcher dispatcher,
        INotificationCopyFactory copy,
        IStringLocalizer<SharedResources> localizer) : base(localizer)
    {
        _teacherRepository = teacherRepository;
        _scheduleRepository = scheduleRepository;
        _availabilityRepository = availabilityRepository;
        _studentRepository = studentRepository;
        _dispatcher = dispatcher;
        _copy = copy;
    }

    public async Task<Response<RescheduleMySessionResultDto>> Handle(
        RescheduleMySessionCommand request,
        CancellationToken cancellationToken)
    {
        var teacher = await _teacherRepository.GetByUserIdAsync(request.UserId);
        if (teacher == null)
            return NotFound<RescheduleMySessionResultDto>("Teacher profile not found.");

        var schedule = await _scheduleRepository.GetByIdForLifecycleAsync(request.Id, cancellationToken);
        if (schedule == null)
            return NotFound<RescheduleMySessionResultDto>("Session not found.");

        if (!TeacherSessionCommandHelpers.TeacherOwnsSchedule(schedule, teacher.Id))
            return Forbidden<RescheduleMySessionResultDto>("This session does not belong to you.");

        if (schedule.Status is not (ScheduleStatus.Scheduled or ScheduleStatus.InProgress))
            return BadRequest<RescheduleMySessionResultDto>(
                $"Cannot reschedule a session in status {schedule.Status}.");

        var availability = await _availabilityRepository.GetTableNoTracking()
            .Include(a => a.TimeSlot)
            .FirstOrDefaultAsync(a => a.Id == request.TeacherAvailabilityId, cancellationToken);

        if (availability == null || !availability.IsActive)
            return BadRequest<RescheduleMySessionResultDto>("Teacher availability slot not found.");

        if (availability.TeacherId != teacher.Id)
            return Forbidden<RescheduleMySessionResultDto>("Availability slot does not belong to you.");

        var duration = availability.TimeSlot.ResolveDurationMinutes();

        var transaction = await _scheduleRepository.BeginTransactionAsync();
        try
        {
            await _scheduleRepository.AcquireTeacherBookingLockAsync(teacher.Id, cancellationToken);
            var studyEnd = await _scheduleRepository.GetPackageStudyEndAsync(schedule.EnrollmentId, cancellationToken);
            var newStart = Qalam.Data.Helpers.PlatformTime.ToUtc(request.NewDate, availability.TimeSlot.StartTime);
            if (studyEnd.HasValue && newStart.AddMinutes(duration > 0 ? duration : schedule.DurationMinutes) > studyEnd)
            {
                await _scheduleRepository.RollBackAsync();
                return BadRequest<RescheduleMySessionResultDto>("The session must finish within the package study period.");
            }
            var booked = await _scheduleRepository.GetScheduledSlotsAsync(request.NewDate, request.NewDate,
                [request.TeacherAvailabilityId], cancellationToken);
            if ((request.NewDate != schedule.Date || request.TeacherAvailabilityId != schedule.TeacherAvailabilityId)
                && booked.Contains((request.NewDate, request.TeacherAvailabilityId)))
            {
                await _scheduleRepository.RollBackAsync();
                return Conflict<RescheduleMySessionResultDto>("The selected time is already booked.");
            }
            schedule.Status = ScheduleStatus.Rescheduled;

            var replacement = new CourseSchedule
            {
                EnrollmentId = schedule.EnrollmentId,
                CourseSessionId = schedule.CourseSessionId,
                Date = request.NewDate,
                TeacherAvailabilityId = request.TeacherAvailabilityId,
                DurationMinutes = duration > 0 ? duration : schedule.DurationMinutes,
                TeachingModeId = schedule.TeachingModeId,
                LocationId = schedule.LocationId,
                Status = ScheduleStatus.Scheduled,
            };

            await _scheduleRepository.AddAsync(replacement);
            await _scheduleRepository.SaveChangesAsync();
            await _scheduleRepository.CommitAsync();

            if (schedule.Enrollment?.Participants is { Count: > 0 } participants)
            {
                var studentIds = participants.Select(p => p.StudentId).ToList();
                var recipients = await _studentRepository.GetOwnerUserIdsForStudentsAsync(studentIds, cancellationToken);
                if (recipients.Count > 0)
                {
                    await _dispatcher.NotifyAsync(
                        recipients,
                        _copy.SessionRescheduled(
                            replacement.Id,
                            schedule.Enrollment?.Course?.Title,
                            PlatformTime.ToUtc(request.NewDate, availability.TimeSlot.StartTime)),
                        cancellationToken);
                }
            }

            return Success(entity: new RescheduleMySessionResultDto
            {
                OriginalScheduleId = schedule.Id,
                NewScheduleId = replacement.Id,
            });
        }
        catch
        {
            await _scheduleRepository.RollBackAsync();
            throw;
        }
    }
}
