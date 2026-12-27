using Microsoft.EntityFrameworkCore;
using Qalam.Data.DTOs.Packages;
using Qalam.Data.Entity.Common.Enums;
using Qalam.Data.Entity.Course;
using Qalam.Data.Helpers;
using Qalam.Infrastructure.Abstracts;
using Qalam.Infrastructure.context;
using Qalam.Service.Abstracts;

namespace Qalam.Service.Packages;

public sealed class PackageBookingService(ApplicationDBContext db, ITeacherAvailabilityRepository availability,
    IScheduleGenerationService scheduler)
{
    internal async Task<List<CourseSchedule>> ValidateAsync(Course course, IReadOnlyCollection<PackageSlotInput> selections,
        DateTime now, DateTime studyEnds, CancellationToken ct)
    {
        var ordered = selections.OrderBy(x => x.SessionNumber).ToArray();
        var sessions = course.Sessions.OrderBy(x => x.SessionNumber).ToArray();
        if (!ordered.Select(x => x.SessionNumber).SequenceEqual(sessions.Select(x => x.SessionNumber))
            || ordered.Length == 0 || ordered.Select(x => (x.Date, x.TeacherAvailabilityId)).Distinct().Count() != ordered.Length)
            throw new PackageException("PackageInvalidSlots");

        var ids = ordered.Select(x => x.TeacherAvailabilityId).Distinct().ToArray();
        var slots = await db.TeacherAvailabilities.AsNoTracking().Include(x => x.TimeSlot)
            .Where(x => ids.Contains(x.Id) && x.TeacherId == course.TeacherId && x.IsActive && x.TimeSlot.IsActive)
            .ToDictionaryAsync(x => x.Id, ct);
        if (slots.Count != ids.Length || ordered.Any(x => x.Date < PlatformTime.ToPlatformDate(now)
            || x.Date > PlatformTime.ToPlatformDate(studyEnds)))
            throw new PackageException("PackageInvalidSlots");

        var first = ordered.Min(x => x.Date);
        var last = ordered.Max(x => x.Date);
        var exceptions = await availability.GetTeacherExceptionsAsync(course.TeacherId, first, last);
        var existing = await db.CourseSchedules.AsNoTracking()
            .Where(x => x.Date >= first.AddDays(-1) && x.Date <= last.AddDays(1)
                && x.TeacherAvailability.TeacherId == course.TeacherId
                && (x.Status == ScheduleStatus.Scheduled || x.Status == ScheduleStatus.InProgress))
            .Select(x => new { x.Date, x.TeacherAvailabilityId, x.TeacherAvailability.TimeSlot.StartTime, x.DurationMinutes })
            .ToListAsync(ct);
        var result = scheduler.PreviewExplicit(course, new CourseEnrollmentRequest(),
            ordered.Select(x => (x.Date, x.TeacherAvailabilityId)).ToArray(), slots, exceptions,
            existing.Where(x => x.TeacherAvailabilityId != null)
                .Select(x => (x.Date, x.TeacherAvailabilityId!.Value)).ToHashSet(), PlatformTime.ToPlatformDate(studyEnds));
        if (result.Conflicts.Count != 0 || !result.FitsInWindow || result.Slots.Count != sessions.Length)
            throw new PackageException("PackageInvalidSlots");

        var schedules = new List<CourseSchedule>();
        for (var i = 0; i < result.Slots.Count; i++)
        {
            var slot = result.Slots[i];
            var timeSlot = slots[slot.TeacherAvailabilityId].TimeSlot;
            var start = PlatformTime.ToUtc(slot.Date, timeSlot.StartTime);
            var end = start.AddMinutes(slot.DurationMinutes);
            if (start <= now || end > studyEnds || slot.DurationMinutes > timeSlot.ResolveDurationMinutes()
                || existing.Any(x => Overlaps(start, end, PlatformTime.ToUtc(x.Date, x.StartTime), x.DurationMinutes)))
                throw new PackageException("PackageInvalidSlots");

            schedules.Add(new CourseSchedule
            {
                CourseSessionId = sessions[i].Id,
                Date = slot.Date,
                TeacherAvailabilityId = slot.TeacherAvailabilityId,
                TeacherAvailability = slots[slot.TeacherAvailabilityId],
                DurationMinutes = slot.DurationMinutes,
                TeachingModeId = course.TeachingModeId,
                Status = ScheduleStatus.Scheduled
            });
        }
        return schedules;
    }

    internal static DateTime StartsAt(CourseSchedule schedule)
        => PlatformTime.ToUtc(schedule.Date, schedule.TeacherAvailability.TimeSlot.StartTime);

    internal static bool Overlaps(DateTime start, DateTime end, DateTime otherStart, int otherMinutes)
        => start < otherStart.AddMinutes(otherMinutes) && otherStart < end;

    internal static void ValidateCombined(IEnumerable<CourseSchedule> schedules)
    {
        // The primary learner attends every session in the package.
        DateTime? previousEnd = null;
        foreach (var schedule in schedules.OrderBy(StartsAt))
        {
            var start = StartsAt(schedule);
            if (start < previousEnd)
                throw new PackageException("PackageInvalidSlots");
            previousEnd = start.AddMinutes(schedule.DurationMinutes);
        }
    }
}
