namespace Qalam.Service.Abstracts;

/// <summary>
/// Builds <see cref="NotificationContent"/> values with consistent bilingual
/// copy and <c>Data</c> payloads (<c>kind</c>, resource id, <c>qalam_route</c>).
/// Each method is pure — callers pass the entity values they already have,
/// the factory does no DB work.
/// </summary>
public interface INotificationCopyFactory
{
    // Offers
    NotificationContent OfferReceived(int offerId, int requestId, string? teacherName, decimal price, string? subjectName);
    NotificationContent OfferUpdated(int offerId, int requestId, string? teacherName, decimal price);
    NotificationContent OfferWithdrawn(int offerId, int requestId, string? teacherName);
    NotificationContent OfferAccepted(int offerId, int requestId, string? studentName);
    NotificationContent OfferRejected(int offerId, int requestId, string? studentName, string? reason);
    NotificationContent OfferAutoRejected(int offerId, int requestId);
    NotificationContent OfferViewed(int offerId, int requestId, string? studentName);

    // Enrollments
    NotificationContent NewEnrollmentRequest(int enrollmentRequestId, string? studentName, string? courseTitle);
    NotificationContent EnrollmentRequestCancelled(int enrollmentRequestId, string? studentName, string? courseTitle);
    NotificationContent EnrollmentApproved(int enrollmentId, string? courseTitle);
    NotificationContent EnrollmentRejected(int enrollmentRequestId, string? courseTitle, string? reason);
    NotificationContent EnrollmentCreated(int enrollmentId, string? studentName, string? courseTitle);
    NotificationContent EnrollmentCancelled(int enrollmentId, string? studentName, string? courseTitle);
    NotificationContent EnrollmentInviteAccepted(int enrollmentId, string? inviteeName, string? courseTitle);
    NotificationContent EnrollmentInviteDeclined(int enrollmentId, string? inviteeName, string? courseTitle);
    NotificationContent EnrollmentInviteCancelled(int enrollmentId, string? courseTitle);
    NotificationContent EnrollmentPaymentReminder(int enrollmentId, string? courseTitle, decimal amountDue);

    // Payments + wallet
    NotificationContent PaymentSucceededForStudent(int enrollmentId, string? courseTitle, decimal amount);
    NotificationContent PaymentSucceededForTeacher(int enrollmentId, string? studentName, string? courseTitle, decimal amount);
    NotificationContent PaymentFailed(int enrollmentId, string? courseTitle, string? reason);
    NotificationContent WalletToppedUp(decimal amount);

    // Sessions
    NotificationContent SessionStarted(int sessionId, string? courseTitle);
    NotificationContent SessionCompleted(int sessionId, string? courseTitle);
    NotificationContent SessionRescheduled(int sessionId, string? courseTitle, DateTime newStartsAt);
    NotificationContent SessionCancelledByTeacher(int sessionId, string? courseTitle, string? reason);
    NotificationContent SessionCancelledByAdmin(int sessionId, string? courseTitle, string? reason);
    NotificationContent SessionReminder24h(int sessionId, string? courseTitle, DateTime startsAt);
    NotificationContent SessionStartingSoon(int sessionId, string? courseTitle, DateTime startsAt);
    NotificationContent SessionAttendanceUpdated(int sessionId, string? courseTitle, string attendanceStatus);
    NotificationContent FeedbackReceived(int sessionId, string? studentName, string? courseTitle, decimal rating);

    // Complaints
    NotificationContent ComplaintFiled(int complaintId, int sessionId, string? studentName);
    NotificationContent ComplaintResolved(int complaintId, int sessionId, string? decision);
    NotificationContent ComplaintResponseRequested(int complaintId, int sessionId);
    NotificationContent ComplaintTeacherResponded(int complaintId, int sessionId);

    // Earnings
    NotificationContent EarningReleased(int sessionId, decimal amount);
    NotificationContent EarningVoided(int sessionId, decimal amount, string? reason);
    NotificationContent EarningHeld(int sessionId, decimal amount, string? reason);

    // Admin -> teacher moderation
    NotificationContent TeacherAccountActivated();
    NotificationContent TeacherAccountBlocked(string? reason);
    NotificationContent TeacherAccountUnblocked();
    NotificationContent TeacherDocumentApproved(int documentId, string? documentLabel);
    NotificationContent TeacherDocumentRejected(int documentId, string? documentLabel, string? reason);
    NotificationContent TeacherDomainApproved(int domainId, string? domainName);
    NotificationContent TeacherDomainQuestionsApproved(int domainId, string? domainName);
    NotificationContent TeacherDomainQuestionsRejected(int domainId, string? domainName, string? reason);
    NotificationContent TeacherDomainRevoked(int domainId, string? domainName);
    NotificationContent TeacherWarned(int sessionId, string? reason);
    NotificationContent TeacherBlockedFromSession(int sessionId, string? reason);
}
