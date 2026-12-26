namespace Qalam.Service.Abstracts;

/// <summary>
/// Single source of truth for notification <c>Type</c> strings persisted to
/// <c>UserNotifications.Type</c> and sent on push <c>data["type"]</c>. Grouped
/// by domain prefix; client apps key icon/color maps off these exact strings.
/// </summary>
public static class NotificationTypes
{
    // Offers (OSR)
    public const string OfferReceived = "OfferReceived";
    public const string OfferUpdated = "OfferUpdated";
    public const string OfferWithdrawn = "OfferWithdrawn";
    public const string OfferAccepted = "OfferAccepted";
    public const string OfferRejected = "OfferRejected";
    public const string OfferAutoRejected = "OfferAutoRejected";
    public const string OfferViewed = "OfferViewed";
    public const string NewQualifiedRequest = "NewQualifiedRequest";

    // Enrollments
    public const string NewEnrollmentRequest = "NewEnrollmentRequest";
    public const string EnrollmentRequestCancelled = "EnrollmentRequestCancelled";
    public const string EnrollmentApproved = "EnrollmentApproved";
    public const string EnrollmentRejected = "EnrollmentRejected";
    public const string EnrollmentCreated = "EnrollmentCreated";
    public const string EnrollmentCancelled = "EnrollmentCancelled";
    public const string EnrollmentInviteAccepted = "EnrollmentInviteAccepted";
    public const string EnrollmentInviteDeclined = "EnrollmentInviteDeclined";
    public const string EnrollmentInviteCancelled = "EnrollmentInviteCancelled";
    public const string EnrollmentPaymentReminder = "EnrollmentPaymentReminder";

    // Payments + wallet
    public const string PaymentSucceeded = "PaymentSucceeded";
    public const string PaymentFailed = "PaymentFailed";
    public const string WalletToppedUp = "WalletToppedUp";
    public const string WalletCredited = "WalletCredited";
    public const string RefundApproved = "RefundApproved";
    public const string RefundCompleted = "RefundCompleted";

    // Sessions
    public const string SessionStarted = "SessionStarted";
    public const string SessionCompleted = "SessionCompleted";
    public const string SessionRescheduled = "SessionRescheduled";
    public const string SessionCancelled = "SessionCancelled";
    public const string SessionCancelledByAdmin = "SessionCancelledByAdmin";
    public const string SessionReminder = "SessionReminder";
    public const string SessionStartingSoon = "SessionStartingSoon";
    public const string SessionAttendanceUpdated = "SessionAttendanceUpdated";
    public const string FeedbackReceived = "FeedbackReceived";

    // Complaints
    public const string ComplaintFiled = "ComplaintFiled";
    public const string ComplaintResolved = "ComplaintResolved";
    public const string ComplaintResponseRequested = "ComplaintResponseRequested";
    public const string ComplaintTeacherResponded = "ComplaintTeacherResponded";

    // Teacher earnings
    public const string EarningReleased = "EarningReleased";
    public const string EarningVoided = "EarningVoided";
    public const string EarningHeld = "EarningHeld";

    // Admin -> teacher moderation
    public const string TeacherAccountActivated = "TeacherAccountActivated";
    public const string TeacherAccountBlocked = "TeacherAccountBlocked";
    public const string TeacherAccountUnblocked = "TeacherAccountUnblocked";
    public const string TeacherDocumentApproved = "TeacherDocumentApproved";
    public const string TeacherDocumentRejected = "TeacherDocumentRejected";
    public const string TeacherDomainApproved = "TeacherDomainApproved";
    public const string TeacherDomainQuestionsApproved = "TeacherDomainQuestionsApproved";
    public const string TeacherDomainQuestionsRejected = "TeacherDomainQuestionsRejected";
    public const string TeacherDomainRevoked = "TeacherDomainRevoked";
    public const string TeacherWarned = "TeacherWarned";
    public const string TeacherBlockedFromSession = "TeacherBlockedFromSession";

    // Messaging
    public const string NewMessage = "NewMessage";
}
