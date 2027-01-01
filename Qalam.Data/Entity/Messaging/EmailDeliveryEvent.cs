namespace Qalam.Data.Entity.Messaging;

/// <summary>
/// A delivery-lifecycle event received from a Resend webhook (delivered, bounced,
/// complained, delivery_delayed, ...). Correlated to our own send via
/// <see cref="MessageId"/> (the X-Qalam-Message-Id header echoed back by Resend).
/// De-duplicated on <see cref="SvixId"/> (stable across webhook retries).
/// </summary>
public class EmailDeliveryEvent
{
    public int Id { get; set; }

    /// <summary>Our message id (from the X-Qalam-Message-Id header). May be null for older/foreign sends.</summary>
    public string? MessageId { get; set; }

    /// <summary>Resend's own email id.</summary>
    public string? ProviderMessageId { get; set; }

    /// <summary>Recipient (normalized lowercase).</summary>
    public string? Email { get; set; }

    /// <summary>Resend event type, e.g. "email.delivered", "email.bounced".</summary>
    public string EventType { get; set; } = string.Empty;

    /// <summary>svix-id of the webhook message; unique to dedupe retries.</summary>
    public string SvixId { get; set; } = string.Empty;

    /// <summary>Short, non-sensitive detail (e.g. bounce type). Never the email body or OTP.</summary>
    public string? Detail { get; set; }

    /// <summary>Event time as reported by Resend.</summary>
    public DateTime OccurredAt { get; set; }

    /// <summary>When we recorded it.</summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
