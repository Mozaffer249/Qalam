using Qalam.MessagingApi.Models.Entities;

namespace Qalam.MessagingApi.Services.Interfaces;

/// <summary>Sends transactional email through the Resend HTTP API.</summary>
public interface IResendEmailClient
{
    /// <summary>
    /// Sends one email. Returns the Resend message id on success, or null when the send was
    /// skipped by the staging recipient allowlist. Throws <see cref="ResendApiException"/> on
    /// an API error (the caller decides retry vs. suppress based on IsPermanent).
    /// </summary>
    Task<string?> SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
}

/// <summary>Raised when the Resend API returns a non-success status.</summary>
public class ResendApiException : Exception
{
    public int StatusCode { get; }

    /// <summary>True for 4xx (except 429) — do not retry; suppress the address.</summary>
    public bool IsPermanent { get; }

    public ResendApiException(int statusCode, bool isPermanent, string message)
        : base(message)
    {
        StatusCode = statusCode;
        IsPermanent = isPermanent;
    }
}
