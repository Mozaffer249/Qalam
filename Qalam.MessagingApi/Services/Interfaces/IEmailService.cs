using Qalam.MessagingApi.Models.Enums;

namespace Qalam.MessagingApi.Services.Interfaces;

public interface IEmailService
{
    Task SendEmailAsync(string email, string subject, string message, EmailKind kind = EmailKind.NoReply);
    Task SendEmailAsync(string email, string subject, string message, SendingStrategy strategy, EmailKind kind = EmailKind.NoReply);
}
