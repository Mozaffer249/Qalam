using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Qalam.Data.Entity.Common.Enums;
using Qalam.Infrastructure.context;
using Qalam.Service.Abstracts;

namespace Qalam.Service.Implementations;

public class UserPushFanoutService : IUserPushFanoutService
{
    private readonly ApplicationDBContext _db;
    private readonly IPushNotificationService _push;
    private readonly ILogger<UserPushFanoutService> _logger;

    public UserPushFanoutService(
        ApplicationDBContext db,
        IPushNotificationService push,
        ILogger<UserPushFanoutService> logger)
    {
        _db = db;
        _push = push;
        _logger = logger;
    }

    public async Task PushToUserAsync(
        int userId,
        string titleAr,
        string titleEn,
        string bodyAr,
        string bodyEn,
        IDictionary<string, object> data,
        CancellationToken cancellationToken = default)
    {
        if (userId <= 0) return;

        try
        {
            var muted = await _db.UserNotificationPreferences.AsNoTracking()
                .AnyAsync(p => p.UserId == userId && !p.PushEnabled, cancellationToken);
            if (muted) return;

            var tokens = await _db.UserDeviceTokens.AsNoTracking()
                .Where(t => t.UserId == userId && t.IsActive)
                .Select(t => t.Token)
                .ToListAsync(cancellationToken);
            if (tokens.Count == 0) return;

            var payload = new Dictionary<string, object>(data)
            {
                ["titleEn"] = titleEn,
                ["bodyEn"] = bodyEn,
            };

            foreach (var token in tokens)
            {
                try
                {
                    await _push.SendPushNotificationAsync(
                        token, titleAr, bodyAr, SendingStrategy.Queued, payload);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex,
                        "Failed to queue push for user {UserId} token {TokenPrefix}",
                        userId, token.Length > 8 ? token[..8] : token);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex,
                "Failed to fan out push for user {UserId}", userId);
        }
    }
}
