namespace Qalam.Service.Abstracts;

/// <summary>
/// Best-effort "send one FCM push to every active, non-muted device of a user."
/// Used by write paths (conversation messages) that do NOT create a notification
/// inbox row but still want to wake the student's phone. Never throws.
/// </summary>
public interface IUserPushFanoutService
{
    Task PushToUserAsync(
        int userId,
        string titleAr,
        string titleEn,
        string bodyAr,
        string bodyEn,
        IDictionary<string, object> data,
        CancellationToken cancellationToken = default);
}
