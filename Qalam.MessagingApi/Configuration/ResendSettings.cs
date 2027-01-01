using Qalam.MessagingApi.Models.Enums;

namespace Qalam.MessagingApi.Configuration;

/// <summary>
/// Send-side configuration for the Resend transactional email provider (per environment).
/// Secrets (ApiKey) come from environment variables / .env, never from source control.
/// </summary>
public class ResendSettings
{
    /// <summary>Resend API key (re_...). Required for sending.</summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>Verified sending domain, e.g. staging-notify.qalam.net.sa or notify.qalam.net.sa.</summary>
    public string SendingDomain { get; set; } = string.Empty;

    /// <summary>Display name on the From header.</summary>
    public string FromName { get; set; } = "Qalam";

    /// <summary>Explicit Reply-To (e.g. info@qalam.net.sa in prod). Empty → handled by SystemEmailMime.</summary>
    public string ReplyToEmail { get; set; } = string.Empty;

    /// <summary>Prefixed to every subject, e.g. "[STAGING]". Empty in production.</summary>
    public string SubjectTag { get; set; } = string.Empty;

    /// <summary>When true (staging), only addresses in AllowedRecipients are mailed; others are skipped.</summary>
    public bool RestrictRecipients { get; set; } = false;

    /// <summary>Approved test recipients when RestrictRecipients is true (appsettings array form).</summary>
    public List<string> AllowedRecipients { get; set; } = new();

    /// <summary>
    /// Comma-separated approved recipients — convenient single env var for compose/.env
    /// (e.g. ResendSettings__AllowedRecipientsCsv=a@x.com,b@y.com). Merged with AllowedRecipients.
    /// </summary>
    public string AllowedRecipientsCsv { get; set; } = string.Empty;

    /// <summary>Environment label attached as a Resend tag (e.g. "staging", "production").</summary>
    public string EnvironmentName { get; set; } = string.Empty;

    // Sender local-parts per EmailKind. Defaults match the spec's five prefixes.
    public string OtpPrefix { get; set; } = "otp";
    public string NotificationPrefix { get; set; } = "notifications";
    public string ReminderPrefix { get; set; } = "reminders";
    public string BillingPrefix { get; set; } = "billing";
    public string NoReplyPrefix { get; set; } = "noreply";

    /// <summary>Resolves the full From address (localpart@SendingDomain) for a given email kind.</summary>
    public string ResolveFromAddress(EmailKind kind)
    {
        var local = kind switch
        {
            EmailKind.Otp => OtpPrefix,
            EmailKind.Notification => NotificationPrefix,
            EmailKind.Reminder => ReminderPrefix,
            EmailKind.Billing => BillingPrefix,
            _ => NoReplyPrefix
        };
        return $"{local}@{SendingDomain}";
    }

    /// <summary>True when the recipient may be mailed under the current (staging) restriction policy.</summary>
    public bool IsRecipientAllowed(string email)
    {
        if (!RestrictRecipients)
            return true;
        if (string.IsNullOrWhiteSpace(email))
            return false;

        var allowed = AllowedRecipients.AsEnumerable();
        if (!string.IsNullOrWhiteSpace(AllowedRecipientsCsv))
            allowed = allowed.Concat(AllowedRecipientsCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

        return allowed.Any(a => string.Equals(a?.Trim(), email.Trim(), StringComparison.OrdinalIgnoreCase));
    }
}
