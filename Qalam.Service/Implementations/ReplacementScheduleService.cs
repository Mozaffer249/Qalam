using Microsoft.EntityFrameworkCore;
using Qalam.Data.Entity.Common.Enums;
using Qalam.Data.Entity.Course;
using Qalam.Data.Helpers;
using Qalam.Infrastructure.context;
using Qalam.Infrastructure.Repositories;
using Qalam.Service.Abstracts;

namespace Qalam.Service.Implementations;

public class ReplacementScheduleService : IReplacementScheduleService
{
    private readonly ApplicationDBContext _db;

    public ReplacementScheduleService(ApplicationDBContext db) => _db = db;

    public async Task<CourseSchedule> CreateAsync(
        CourseSchedule source,
        string note,
        DateOnly? date = null,
        int? teacherAvailabilityId = null,
        int? durationMinutes = null,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = _db.Database.CurrentTransaction == null
            ? await _db.Database.BeginTransactionAsync(cancellationToken) : null;
        var selectedAvailabilityId = teacherAvailabilityId ?? source.TeacherAvailabilityId;
        var studyEnd = await _db.Enrollments.Where(x => x.Id == source.EnrollmentId)
            .Select(x => x.PackageSubscription != null ? x.PackageSubscription.StudyEndsAt : null)
            .SingleOrDefaultAsync(cancellationToken);
        var availability = await _db.TeacherAvailabilities.Include(x => x.TimeSlot)
            .SingleOrDefaultAsync(x => x.Id == selectedAvailabilityId, cancellationToken);
        if (availability != null)
            await PackageLocks.AcquireAsync(_db, $"teacher-booking:{availability.TeacherId}", cancellationToken);

        var today = PlatformTime.ToPlatformDate(DateTime.UtcNow);
        var replacement = new CourseSchedule
        {
            EnrollmentId = source.EnrollmentId,
            CourseSessionId = source.CourseSessionId,
            Date = date ?? (source.Date > today ? source.Date : today.AddDays(7)),
            TeacherAvailabilityId = teacherAvailabilityId ?? source.TeacherAvailabilityId,
            DurationMinutes = durationMinutes is > 0 ? durationMinutes.Value : source.DurationMinutes,
            TeachingModeId = source.TeachingModeId,
            LocationId = source.LocationId,
            Status = ScheduleStatus.Scheduled,
            TeacherNote = note.Length > 500 ? note[..500] : note,
            ReplacesScheduleId = source.Id,
            CreatedAt = DateTime.UtcNow,
        };

        if (studyEnd.HasValue && (availability == null
            || PlatformTime.ToUtc(replacement.Date, availability.TimeSlot.StartTime).AddMinutes(replacement.DurationMinutes) > studyEnd))
            throw new InvalidOperationException("The session must finish within the package study period.");

        var occupied = await _db.CourseSchedules.AnyAsync(x => x.Id != source.Id && x.Date == replacement.Date
            && x.TeacherAvailabilityId == selectedAvailabilityId
            && (x.Status == ScheduleStatus.Scheduled || x.Status == ScheduleStatus.InProgress), cancellationToken);
        if (occupied)
            throw new InvalidOperationException("The selected time is already booked.");

        _db.CourseSchedules.Add(replacement);
        await _db.SaveChangesAsync(cancellationToken);
        if (transaction != null)
            await transaction.CommitAsync(cancellationToken);
        return replacement;
    }

    public async Task<CourseSchedule> RescheduleAsync(
        CourseSchedule original,
        int teacherId,
        DateOnly date,
        int teacherAvailabilityId,
        ScheduleCancellationReason reason,
        int? policyCaseId,
        string note,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = _db.Database.CurrentTransaction == null
            ? await _db.Database.BeginTransactionAsync(cancellationToken) : null;
        await PackageLocks.AcquireAsync(_db, $"teacher-booking:{teacherId}", cancellationToken);
        var slot = await _db.TeacherAvailabilities
            .Include(a => a.TimeSlot)
            .FirstOrDefaultAsync(a => a.Id == teacherAvailabilityId, cancellationToken);
        if (slot == null || !slot.IsActive || slot.TeacherId != teacherId)
            throw new InvalidOperationException("The selected time is not available for this teacher.");

        if (PlatformTime.ToUtc(date, slot.TimeSlot.StartTime) <= DateTime.UtcNow)
            throw new InvalidOperationException("The new time must be in the future.");

        var taken = await _db.CourseSchedules.AnyAsync(s => s.Date == date
                                                             && s.TeacherAvailabilityId == teacherAvailabilityId
                                                             && (s.Status == ScheduleStatus.Scheduled || s.Status == ScheduleStatus.InProgress),
            cancellationToken);
        if (taken)
            throw new InvalidOperationException("The selected time is already booked.");

        original.Status = ScheduleStatus.Rescheduled;
        original.CancellationReason = reason;
        original.PolicyCaseId = policyCaseId ?? original.PolicyCaseId;

        var replacement = await CreateAsync(original, note, date, slot.Id, slot.TimeSlot.ResolveDurationMinutes(), cancellationToken);
        if (transaction != null)
            await transaction.CommitAsync(cancellationToken);
        return replacement;
    }
}
