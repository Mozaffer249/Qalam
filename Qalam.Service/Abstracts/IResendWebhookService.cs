namespace Qalam.Service.Abstracts;

public enum ResendWebhookStatus
{
    Ok,
    Duplicate,
    InvalidSignature,
    BadRequest,
    NotConfigured
}

public record ResendWebhookResult(ResendWebhookStatus Status, string Message);

/// <summary>
/// Verifies and processes Resend email webhooks (delivered/bounced/complained/...).
/// Verification uses the Svix signature scheme; bounces and complaints feed the suppression list.
/// </summary>
public interface IResendWebhookService
{
    Task<ResendWebhookResult> HandleAsync(
        string rawBody,
        IDictionary<string, string> headers,
        CancellationToken cancellationToken = default);
}
