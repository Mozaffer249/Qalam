namespace Qalam.Data.Helpers;

/// <summary>
/// Webhook-side Resend configuration used by Qalam.Api (the public surface that receives
/// Resend's signed webhooks). The send-side settings live in Qalam.MessagingApi.
/// </summary>
public class ResendWebhookSettings
{
    /// <summary>
    /// Svix signing secret for this endpoint (whsec_...). Used to verify webhook signatures.
    /// Comes from environment / .env, never source control.
    /// </summary>
    public string WebhookSigningSecret { get; set; } = string.Empty;

    /// <summary>
    /// Tolerance (seconds) for the svix-timestamp replay check. Default 5 minutes.
    /// </summary>
    public int ToleranceSeconds { get; set; } = 300;
}
