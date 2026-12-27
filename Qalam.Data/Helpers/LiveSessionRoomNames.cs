namespace Qalam.Data.Helpers;

public static class LiveSessionRoomNames
{
    public const string Prefix = "qalam-session-";
    public const string GroupPrefix = "qalam-group-session-";

    public static string ForSchedule(int courseScheduleId) => $"{Prefix}{courseScheduleId}";

    /// <summary>
    /// Shared room for an Open Group cohort session. All enrolled students' per-student schedules
    /// that link to the same <c>CourseGroupSession</c> join this one room, and so does the teacher.
    /// </summary>
    public static string ForGroupSession(int courseGroupSessionId) => $"{GroupPrefix}{courseGroupSessionId}";

    public static bool TryParseGroupSessionId(string? roomName, out int courseGroupSessionId)
    {
        courseGroupSessionId = 0;
        if (string.IsNullOrWhiteSpace(roomName))
            return false;
        if (!roomName.StartsWith(GroupPrefix, StringComparison.OrdinalIgnoreCase))
            return false;
        return int.TryParse(roomName.AsSpan(GroupPrefix.Length), out courseGroupSessionId) && courseGroupSessionId > 0;
    }

    public static bool TryParseScheduleId(string? roomName, out int courseScheduleId)
    {
        courseScheduleId = 0;
        if (string.IsNullOrWhiteSpace(roomName))
            return false;

        if (!roomName.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))
            return false;

        return int.TryParse(roomName.AsSpan(Prefix.Length), out courseScheduleId) && courseScheduleId > 0;
    }
}
