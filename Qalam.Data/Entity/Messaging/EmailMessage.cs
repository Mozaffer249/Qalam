using Qalam.Data.Entity.Common.Enums;

namespace Qalam.Data.Entity.Messaging
{
    public class EmailMessage
    {
        public string MessageId { get; set; } = string.Empty;
        public string To { get; set; } = string.Empty;
        public string Subject { get; set; } = string.Empty;
        public string Body { get; set; } = string.Empty;
        /// <summary>Category → Resend sender prefix. Defaults to NoReply (0).</summary>
        public EmailKind Kind { get; set; } = EmailKind.NoReply;
        public DateTime QueuedAt { get; set; }
    }
}
