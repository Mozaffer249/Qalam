namespace Qalam.MessagingApi.Models.Enums;

/// <summary>
/// Category of transactional email. Maps to a Resend sender prefix
/// (otp@, notifications@, reminders@, billing@, noreply@) via ResendSettings.
/// NoReply = 0 so an unset value defaults to the safe generic sender.
/// Mirrors <c>Qalam.Data.Entity.Common.Enums.EmailKind</c> (cross-service queue contract).
/// </summary>
public enum EmailKind
{
    NoReply = 0,
    Otp = 1,
    Notification = 2,
    Reminder = 3,
    Billing = 4
}
