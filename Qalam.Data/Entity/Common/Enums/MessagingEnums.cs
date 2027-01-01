namespace Qalam.Data.Entity.Common.Enums
{
    public enum MessageStatus
    {
        Queued,
        Processing,
        Sent,
        Delivered,
        Failed,
        Cancelled
    }

    public enum MessageType
    {
        Email,
        SMS,
        PushNotification
    }

    public enum SendingStrategy
    {
        Direct,
        Queued,
        Fallback
    }

    /// <summary>
    /// Category of transactional email. Maps to a Resend sender prefix
    /// (otp@, notifications@, reminders@, billing@, noreply@) via ResendSettings.
    /// NoReply = 0 so an unset value defaults to the safe generic sender.
    /// </summary>
    public enum EmailKind
    {
        NoReply = 0,
        Otp = 1,
        Notification = 2,
        Reminder = 3,
        Billing = 4
    }
}
