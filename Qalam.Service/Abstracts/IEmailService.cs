using Qalam.Data.Entity.Common.Enums;

namespace Qalam.Service.Abstracts
{
    public interface IEmailService
    {
        Task SendEmailAsync(string email, string subject, string message, EmailKind kind = EmailKind.NoReply);
        Task SendEmailAsync(string email, string subject, string message, SendingStrategy strategy, EmailKind kind = EmailKind.NoReply);
    }
}
