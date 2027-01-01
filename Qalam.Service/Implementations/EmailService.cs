using Microsoft.Extensions.Logging;
using MimeKit;
using Qalam.Data.Entity.Common.Enums;
using Qalam.Data.Entity.Messaging;
using Qalam.Service.Abstracts;

namespace Qalam.Service.Implementations
{
    /// <summary>
    /// Producer-side email entry point. Validates + suppression-checks, then enqueues to RabbitMQ.
    /// The actual transport is centralized in Qalam.MessagingApi's consumer, which sends via the
    /// Resend API. (Previously this class also sent inline over SMTP for the Direct strategy; that
    /// path is removed so there is a single transport. The strategy arg is kept for compatibility —
    /// all strategies now enqueue.)
    /// </summary>
    public class EmailService : IEmailService
    {
        private readonly ILogger<EmailService> _logger;
        private readonly IRabbitMQService _rabbitMQService;
        private readonly IEmailSuppressionService _suppressionService;

        public EmailService(
            ILogger<EmailService> logger,
            IRabbitMQService rabbitMQService,
            IEmailSuppressionService suppressionService)
        {
            _logger = logger;
            _rabbitMQService = rabbitMQService;
            _suppressionService = suppressionService;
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

            await _rabbitMQService.QueueEmailAsync(new EmailMessage
            {
                MessageId = Guid.NewGuid().ToString(),
                To = email,
                Subject = subject,
                Body = message,
                Kind = kind,
                QueuedAt = DateTime.UtcNow
            });
            _logger.LogInformation("Email queued for delivery to: {Email} (Kind: {Kind})", email, kind);
        }

        private static void EnsureValidEmailAddress(string email)
        {
            if (string.IsNullOrWhiteSpace(email) || !MailboxAddress.TryParse(email, out _))
                throw new ArgumentException($"Invalid email address: '{email}'", nameof(email));
        }
    }
}
