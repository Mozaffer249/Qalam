using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using Qalam.MessagingApi.Configuration;
using Qalam.MessagingApi.Models.Entities;
using Qalam.MessagingApi.Services.Interfaces;

namespace Qalam.MessagingApi.Services;

/// <summary>
/// Resend HTTP API transport. POSTs to https://api.resend.com/emails with:
/// - From resolved from the email kind (otp@/notifications@/… sender prefix),
/// - an Idempotency-Key = our MessageId (Resend dedupes for 24h),
/// - an X-Qalam-Message-Id header so delivery webhooks correlate back to our record,
/// - tags for kind + environment.
/// Applies the staging recipient allowlist and subject tag from ResendSettings.
/// </summary>
public class ResendEmailClient : IResendEmailClient
{
    private const string SendPath = "emails";
    public const string CorrelationHeader = "X-Qalam-Message-Id";

    private readonly HttpClient _http;
    private readonly ResendSettings _settings;
    private readonly ILogger<ResendEmailClient> _logger;

    public ResendEmailClient(HttpClient http, IOptions<ResendSettings> settings, ILogger<ResendEmailClient> logger)
    {
        _http = http;
        _settings = settings.Value;
        _logger = logger;
        if (_http.BaseAddress is null)
            _http.BaseAddress = new Uri("https://api.resend.com/");
    }

    public async Task<string?> SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        if (!_settings.IsRecipientAllowed(message.To))
        {
            // Staging guardrail: never mail a non-approved recipient. Skip (not an error).
            _logger.LogWarning("Resend send skipped — recipient not in staging allowlist (MessageId: {MessageId})",
                message.MessageId);
            return null;
        }

        var from = _settings.FromName is { Length: > 0 }
            ? $"{_settings.FromName} <{_settings.ResolveFromAddress(message.Kind)}>"
            : _settings.ResolveFromAddress(message.Kind);

        var subject = string.IsNullOrWhiteSpace(_settings.SubjectTag)
            ? message.Subject
            : $"{_settings.SubjectTag} {message.Subject}".Trim();

        var html = SystemEmailMime.EnsureDoNotReplyHtmlFooter(message.Body);
        var replyTo = SystemEmailMime.ResolveReplyTo(_settings.ReplyToEmail, _settings.ResolveFromAddress(message.Kind));

        var headers = new Dictionary<string, string>
        {
            [CorrelationHeader] = message.MessageId,
            ["Auto-Submitted"] = "auto-generated",
            ["X-Auto-Response-Suppress"] = "All"
        };

        var payload = new Dictionary<string, object?>
        {
            ["from"] = from,
            ["to"] = new[] { message.To },
            ["subject"] = subject,
            ["html"] = html,
            ["headers"] = headers,
            ["tags"] = new[]
            {
                new { name = "kind", value = message.Kind.ToString() },
                new { name = "env", value = string.IsNullOrWhiteSpace(_settings.EnvironmentName) ? "unknown" : _settings.EnvironmentName }
            }
        };
        if (!string.IsNullOrWhiteSpace(replyTo))
            payload["reply_to"] = replyTo;

        using var request = new HttpRequestMessage(HttpMethod.Post, SendPath)
        {
            Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json")
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _settings.ApiKey);
        if (!string.IsNullOrWhiteSpace(message.MessageId))
            request.Headers.TryAddWithoutValidation("Idempotency-Key", message.MessageId);

        HttpResponseMessage response;
        try
        {
            response = await _http.SendAsync(request, cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            // Network/timeout — transient, let the consumer retry.
            throw new ResendApiException(0, isPermanent: false, $"Resend request failed: {ex.Message}");
        }

        var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);

        if (response.IsSuccessStatusCode)
        {
            var id = TryExtractId(responseBody);
            _logger.LogInformation("Resend accepted email (MessageId: {MessageId}, ResendId: {ResendId})",
                message.MessageId, id);
            return id;
        }

        // 409: idempotency-key reused with a different payload. Our MessageId is unique per message,
        // so treat this as already-accepted rather than poison-looping.
        if (response.StatusCode == HttpStatusCode.Conflict)
        {
            _logger.LogWarning("Resend returned 409 for MessageId {MessageId}; treating as already sent.",
                message.MessageId);
            return null;
        }

        var status = (int)response.StatusCode;
        var transient = status == 429 || status >= 500;
        throw new ResendApiException(status, isPermanent: !transient,
            $"Resend API {status}: {Truncate(responseBody, 500)}");
    }

    private static string? TryExtractId(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.TryGetProperty("id", out var id) ? id.GetString() : null;
        }
        catch
        {
            return null;
        }
    }

    private static string Truncate(string value, int max)
        => string.IsNullOrEmpty(value) || value.Length <= max ? value : value[..max];
}
