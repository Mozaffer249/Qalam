using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Qalam.Data.Entity.Common.Enums;
using Qalam.Data.Entity.Messaging;
using Qalam.Data.Helpers;
using Qalam.Infrastructure.context;
using Qalam.Service.Abstracts;
using Qalam.Service.Email;

namespace Qalam.Service.Implementations;

/// <summary>
/// Processes Resend email webhooks. Verifies the Svix signature against the raw body, de-dupes on
/// svix-id, records an <see cref="EmailDeliveryEvent"/>, and suppresses the recipient on bounce or
/// complaint. Correlates back to our send via the X-Qalam-Message-Id header Resend echoes.
/// </summary>
public class ResendWebhookService : IResendWebhookService
{
    private const string CorrelationHeaderName = "X-Qalam-Message-Id";

    private readonly ResendWebhookSettings _settings;
    private readonly IEmailSuppressionService _suppression;
    private readonly ApplicationDBContext _db;
    private readonly ILogger<ResendWebhookService> _logger;

    public ResendWebhookService(
        IOptions<ResendWebhookSettings> settings,
        IEmailSuppressionService suppression,
        ApplicationDBContext db,
        ILogger<ResendWebhookService> logger)
    {
        _settings = settings.Value;
        _suppression = suppression;
        _db = db;
        _logger = logger;
    }

    public async Task<ResendWebhookResult> HandleAsync(
        string rawBody,
        IDictionary<string, string> headers,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_settings.WebhookSigningSecret))
        {
            _logger.LogError("Resend webhook received but no signing secret is configured.");
            return new ResendWebhookResult(ResendWebhookStatus.NotConfigured, "Webhook signing secret not configured.");
        }

        var svixId = Get(headers, "svix-id");
        var svixTimestamp = Get(headers, "svix-timestamp");
        var svixSignature = Get(headers, "svix-signature");

        if (string.IsNullOrWhiteSpace(svixId) || string.IsNullOrWhiteSpace(svixTimestamp) || string.IsNullOrWhiteSpace(svixSignature))
            return new ResendWebhookResult(ResendWebhookStatus.BadRequest, "Missing svix headers.");

        if (!SvixSignatureVerifier.Verify(_settings.WebhookSigningSecret, svixId!, svixTimestamp!,
                rawBody, svixSignature!, _settings.ToleranceSeconds, DateTimeOffset.UtcNow))
        {
            _logger.LogWarning("Resend webhook signature verification failed (svix-id: {SvixId}).", svixId);
            return new ResendWebhookResult(ResendWebhookStatus.InvalidSignature, "Invalid signature.");
        }

        // De-dupe on svix-id (stable across retries of the same message).
        if (await _db.EmailDeliveryEvents.AnyAsync(e => e.SvixId == svixId, cancellationToken))
            return new ResendWebhookResult(ResendWebhookStatus.Duplicate, "Already processed.");

        string eventType;
        string? providerMessageId = null;
        string? correlationId = null;
        string? detail = null;
        DateTime occurredAt = DateTime.UtcNow;
        var recipients = new List<string>();

        try
        {
            using var doc = JsonDocument.Parse(rawBody);
            var root = doc.RootElement;
            eventType = root.TryGetProperty("type", out var t) ? t.GetString() ?? "unknown" : "unknown";

            if (root.TryGetProperty("created_at", out var created) &&
                DateTime.TryParse(created.GetString(), out var parsedCreated))
                occurredAt = parsedCreated.ToUniversalTime();

            if (root.TryGetProperty("data", out var data))
            {
                if (data.TryGetProperty("email_id", out var eid))
                    providerMessageId = eid.GetString();

                recipients = ExtractRecipients(data);
                correlationId = ExtractCorrelationId(data);
                detail = ExtractDetail(data);
            }
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Resend webhook body was not valid JSON (svix-id: {SvixId}).", svixId);
            return new ResendWebhookResult(ResendWebhookStatus.BadRequest, "Invalid JSON body.");
        }

        _db.EmailDeliveryEvents.Add(new EmailDeliveryEvent
        {
            MessageId = correlationId,
            ProviderMessageId = providerMessageId,
            Email = recipients.FirstOrDefault(),
            EventType = eventType,
            SvixId = svixId!,
            Detail = Truncate(detail, 2000),
            OccurredAt = occurredAt
        });
        await _db.SaveChangesAsync(cancellationToken);

        // Feed the suppression list on hard bounce / complaint.
        var reason = eventType switch
        {
            "email.bounced" => (EmailSuppressionReason?)EmailSuppressionReason.HardBounce,
            "email.complained" => EmailSuppressionReason.Complaint,
            _ => null
        };
        if (reason is not null)
        {
            foreach (var recipient in recipients.Where(r => !string.IsNullOrWhiteSpace(r)))
            {
                try
                {
                    await _suppression.SuppressAsync(recipient, reason.Value,
                        EmailSuppressionSource.ResendWebhook, Truncate(detail, 2000), cancellationToken);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to suppress {Email} from Resend {Event}", recipient, eventType);
                }
            }
        }

        _logger.LogInformation("Processed Resend webhook {Event} (svix-id: {SvixId}, messageId: {MessageId})",
            eventType, svixId, correlationId);
        return new ResendWebhookResult(ResendWebhookStatus.Ok, "Processed.");
    }

    private static List<string> ExtractRecipients(JsonElement data)
    {
        var result = new List<string>();
        if (data.TryGetProperty("to", out var to))
        {
            if (to.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in to.EnumerateArray())
                    if (item.GetString() is { Length: > 0 } s) result.Add(s);
            }
            else if (to.ValueKind == JsonValueKind.String && to.GetString() is { Length: > 0 } single)
            {
                result.Add(single);
            }
        }
        return result;
    }

    private static string? ExtractCorrelationId(JsonElement data)
    {
        if (!data.TryGetProperty("headers", out var headers) || headers.ValueKind != JsonValueKind.Array)
            return null;
        foreach (var h in headers.EnumerateArray())
        {
            if (h.TryGetProperty("name", out var name) &&
                string.Equals(name.GetString(), CorrelationHeaderName, StringComparison.OrdinalIgnoreCase) &&
                h.TryGetProperty("value", out var value))
                return value.GetString();
        }
        return null;
    }

    private static string? ExtractDetail(JsonElement data)
    {
        if (data.TryGetProperty("bounce", out var bounce) && bounce.ValueKind == JsonValueKind.Object)
        {
            var type = bounce.TryGetProperty("type", out var bt) ? bt.GetString() : null;
            var subType = bounce.TryGetProperty("subType", out var bst) ? bst.GetString() : null;
            return string.Join(" / ", new[] { type, subType }.Where(x => !string.IsNullOrWhiteSpace(x)));
        }
        return null;
    }

    private static string? Get(IDictionary<string, string> headers, string key)
        => headers.TryGetValue(key, out var v) ? v : null;

    private static string? Truncate(string? value, int max)
        => string.IsNullOrEmpty(value) || value.Length <= max ? value : value[..max];
}
