using Microsoft.Extensions.Options;
using MimeKit;
using Qalam.MessagingApi.Configuration;
using Qalam.MessagingApi.Models.Entities;
using Qalam.MessagingApi.Models.Enums;
using Qalam.MessagingApi.Services.Interfaces;

namespace Qalam.MessagingApi.Services;

public class EmailService : IEmailService
{
    private readonly ResendSettings _resendSettings;
    private readonly ILogger<EmailService> _logger;
    private readonly IMessageQueueService _messageQueueService;
    private readonly IEmailSuppressionService _suppressionService;
    private readonly IResendEmailClient _resendClient;

    public EmailService(
        IOptions<ResendSettings> resendSettings,
        ILogger<EmailService> logger,
        IMessageQueueService messageQueueService,
        IEmailSuppressionService suppressionService,
        IResendEmailClient resendClient)
    {
        _resendSettings = resendSettings.Value;
        _logger = logger;
        _messageQueueService = messageQueueService;
        _suppressionService = suppressionService;
        _resendClient = resendClient;
    }

    public Task SendEmailAsync(string email, string subject, string message, EmailKind kind = EmailKind.NoReply)
        => SendEmailAsync(email, subject, message, SendingStrategy.Queued, kind);

    public async Task SendEmailAsync(string email, string subject, string message, SendingStrategy strategy, EmailKind kind = EmailKind.NoReply)
    {
        EnsureValidEmailAddress(email);

        if (await _suppressionService.IsSuppressedAsync(email))
        {
            _logger.LogWarning("Skipping email to suppressed address: {Email}", email);
            return;
        }

        switch (strategy)
        {
            case SendingStrategy.Direct:
                await SendDirectAsync(email, subject, message, kind);
                break;
            case SendingStrategy.Queued:
                await QueueEmailAsync(email, subject, message, kind);
                break;
            case SendingStrategy.Fallback:
                await SendWithFallbackAsync(email, subject, message, kind);
                break;
            default:
                throw new ArgumentException($"Unknown email sending strategy: {strategy}");
        }
    }

    private async Task SendDirectAsync(string email, string subject, string body, EmailKind kind)
    {
        var resendId = await _resendClient.SendAsync(new EmailMessage
        {
            MessageId = Guid.NewGuid().ToString(),
            To = email,
            Subject = subject,
            Body = body,
            IsHtml = true,
            Kind = kind
        });
        _logger.LogInformation("Email sent via Resend (Direct) to: {Email} (ResendId: {ResendId})", email, resendId);
    }

    private async Task QueueEmailAsync(string email, string subject, string body, EmailKind kind)
    {
        await _messageQueueService.QueueEmailAsync(new EmailMessage
        {
            MessageId = Guid.NewGuid().ToString(),
            To = email,
            Subject = subject,
            Body = body,
            IsHtml = true,
            Kind = kind
        });
        _logger.LogInformation("Email queued for delivery to: {Email}", email);
    }

    private async Task SendWithFallbackAsync(string email, string subject, string body, EmailKind kind)
    {
        try
        {
            await SendDirectAsync(email, subject, body, kind);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Direct email failed to: {Email}, falling back to queue", email);
            try
            {
                await QueueEmailAsync(email, subject, body, kind);
            }
            catch (Exception queueEx)
            {
                _logger.LogError(queueEx, "Failed to queue email to: {Email}. Email will be lost.", email);
                throw;
            }
        }
    }

    private static void EnsureValidEmailAddress(string email)
    {
        if (string.IsNullOrWhiteSpace(email) || !MailboxAddress.TryParse(email, out _))
            throw new ArgumentException($"Invalid email address: '{email}'", nameof(email));
    }
}
