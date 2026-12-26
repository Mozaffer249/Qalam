using Microsoft.EntityFrameworkCore;
using Qalam.Data.DTOs.OpenSessionRequests;
using Qalam.Data.Entity.Common.Enums;
using Qalam.Data.Helpers;
using Qalam.Infrastructure.context;

namespace Qalam.Service.Helpers;

/// <summary>
/// Result returned by <see cref="StudentOsrConflictChecker.CheckAsync"/> when a proposed
/// session's UTC interval overlaps an existing live OSR session for the same learner.
/// </summary>
public sealed record OsrSessionConflict(
    int ExistingOsrId,
    int ExistingSessionSequenceNumber,
    int ProposedSessionSequenceNumber,
    DateOnly ProposedDate,
    DateTime ProposedStartUtc,
    DateTime ProposedEndUtc,
    DateTime ExistingStartUtc,
    DateTime ExistingEndUtc);

/// <summary>
/// Blocks a student from creating two OSRs whose sessions overlap in time. Scans every
/// OSR in a <see cref="OpenSessionRequestStatusSets.StudentOpen"/> status for the learner
/// in the date window covered by the proposal, then compares UTC intervals.
/// </summary>
public static class StudentOsrConflictChecker
{
    /// <summary>Error prefix the Flutter wizards key off to surface the clash inline.</summary>
    public const string ErrorPrefix = "OSR_SESSION_CONFLICT";

    public static async Task<OsrSessionConflict?> CheckAsync(
        ApplicationDBContext db,
        int studentId,
        IEnumerable<CreateOpenSessionRequestSessionDto> proposedSessions,
        int? excludeOsrId,
        CancellationToken cancellationToken)
    {
        var proposed = proposedSessions
            .Where(s => s.TimeSlotId > 0 && s.PreferredDate != default)
            .ToList();
        if (proposed.Count == 0) return null;

        var slotIds = proposed.Select(s => s.TimeSlotId).Distinct().ToList();
        var slots = await db.TimeSlots
            .AsNoTracking()
            .Where(t => slotIds.Contains(t.Id))
            .Select(t => new
            {
                t.Id,
                t.StartTime,
                t.EndTime,
                t.DurationMinutes,
            })
            .ToDictionaryAsync(t => t.Id, cancellationToken);

        var proposedIntervals = new List<(int Seq, DateOnly Date, DateTime StartUtc, DateTime EndUtc)>();
        foreach (var s in proposed)
        {
            if (!slots.TryGetValue(s.TimeSlotId, out var slot)) continue;

            var duration = s.DurationMinutes > 0
                ? s.DurationMinutes
                : Data.Entity.Common.TimeSlot.SpanMinutes(slot.StartTime, slot.EndTime);
            if (duration <= 0) continue;

            var startUtc = PlatformTime.ToUtc(s.PreferredDate, slot.StartTime);
            var endUtc = startUtc.AddMinutes(duration);
            proposedIntervals.Add((s.SequenceNumber, s.PreferredDate, startUtc, endUtc));
        }

        if (proposedIntervals.Count == 0) return null;

        // Pull candidates on the proposed days and the day before (to catch overnight slots
        // that start the previous day and spill into one of ours).
        var minDate = proposed.Min(s => s.PreferredDate).AddDays(-1);
        var maxDate = proposed.Max(s => s.PreferredDate);
        var activeStatuses = OpenSessionRequestStatusSets.StudentOpen;

        var candidateQuery = db.OpenSessionRequestSessions
            .AsNoTracking()
            .Where(s =>
                s.PreferredDate != null &&
                s.PreferredDate >= minDate &&
                s.PreferredDate <= maxDate &&
                s.TimeSlotId != null &&
                s.OpenSessionRequest.StudentId == studentId &&
                activeStatuses.Contains(s.OpenSessionRequest.Status));
        if (excludeOsrId.HasValue)
            candidateQuery = candidateQuery.Where(s => s.SessionRequestId != excludeOsrId.Value);

        var candidates = await candidateQuery
            .Select(s => new
            {
                OpenSessionRequestId = s.SessionRequestId,
                s.SequenceNumber,
                PreferredDate = s.PreferredDate!.Value,
                SlotStart = s.TimeSlot!.StartTime,
                SlotEnd = s.TimeSlot!.EndTime,
                SlotDuration = s.TimeSlot.DurationMinutes,
                SessionDuration = s.DurationMinutes,
            })
            .ToListAsync(cancellationToken);

        if (candidates.Count == 0) return null;

        foreach (var candidate in candidates)
        {
            var duration = candidate.SessionDuration > 0
                ? candidate.SessionDuration
                : (candidate.SlotDuration > 0
                    ? candidate.SlotDuration
                    : Data.Entity.Common.TimeSlot.SpanMinutes(candidate.SlotStart, candidate.SlotEnd));
            if (duration <= 0) continue;

            var existingStart = PlatformTime.ToUtc(candidate.PreferredDate, candidate.SlotStart);
            var existingEnd = existingStart.AddMinutes(duration);

            foreach (var p in proposedIntervals)
            {
                // Half-open intervals [start, end). Overlap iff a.start < b.end && b.start < a.end.
                if (p.StartUtc < existingEnd && existingStart < p.EndUtc)
                {
                    return new OsrSessionConflict(
                        ExistingOsrId: candidate.OpenSessionRequestId,
                        ExistingSessionSequenceNumber: candidate.SequenceNumber,
                        ProposedSessionSequenceNumber: p.Seq,
                        ProposedDate: p.Date,
                        ProposedStartUtc: p.StartUtc,
                        ProposedEndUtc: p.EndUtc,
                        ExistingStartUtc: existingStart,
                        ExistingEndUtc: existingEnd);
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Formats the clash into a stable Ar message the wizard can surface as a snackbar.
    /// The <see cref="ErrorPrefix"/> + pipe-separated id/seq payload is parsed by the client.
    /// </summary>
    public static string FormatMessage(OsrSessionConflict clash)
    {
        var localStart = TimeZoneInfo.ConvertTimeFromUtc(
            DateTime.SpecifyKind(clash.ProposedStartUtc, DateTimeKind.Utc),
            PlatformTime.TimeZone);
        return
            $"{ErrorPrefix}|requestId={clash.ExistingOsrId}" +
            $"|proposedSeq={clash.ProposedSessionSequenceNumber}" +
            $"|existingSeq={clash.ExistingSessionSequenceNumber}" +
            $"|date={clash.ProposedDate:yyyy-MM-dd}" +
            $"|time={localStart:HH:mm}" +
            $"|msg=الجلسة رقم {clash.ProposedSessionSequenceNumber} بتاريخ {clash.ProposedDate:yyyy-MM-dd} " +
            $"الساعة {localStart:HH:mm} تتعارض مع طلب آخر لنفس الطالب (#{clash.ExistingOsrId}).";
    }
}
