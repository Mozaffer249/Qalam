using System.Globalization;
using Qalam.Service.Abstracts;

namespace Qalam.Service.Implementations;

public class NotificationCopyFactory : INotificationCopyFactory
{
    private static string Sar(decimal amount) =>
        amount.ToString("0.##", CultureInfo.InvariantCulture) + " SAR";

    private static string NameOr(string? name, string fallbackAr, string fallbackEn, out string ar, out string en)
    {
        var trimmed = name?.Trim();
        var has = !string.IsNullOrEmpty(trimmed);
        ar = has ? trimmed! : fallbackAr;
        en = has ? trimmed! : fallbackEn;
        return has ? trimmed! : fallbackEn;
    }

    private static NotificationContent Build(
        string type,
        string titleAr,
        string titleEn,
        string bodyAr,
        string bodyEn,
        string kind,
        string idKey,
        int id,
        string qalamRoute,
        IReadOnlyDictionary<string, object?>? extra = null)
    {
        var data = new Dictionary<string, object?>
        {
            ["kind"] = kind,
            [idKey] = id,
            ["qalam_route"] = qalamRoute,
        };
        if (extra != null)
        {
            foreach (var (key, value) in extra)
            {
                data[key] = value;
            }
        }
        return new NotificationContent(type, titleAr, titleEn, bodyAr, bodyEn, data);
    }

    // ---------------- Offers ----------------

    public NotificationContent OfferReceived(int offerId, int requestId, string? teacherName, decimal price, string? subjectName)
    {
        NameOr(teacherName, "معلّم", "a teacher", out var tAr, out var tEn);
        var subj = string.IsNullOrWhiteSpace(subjectName) ? "" : $" · {subjectName}";
        return Build(
            NotificationTypes.OfferReceived,
            "عرض جلسة جديد",
            "New session offer",
            $"قدّم {tAr} عرضًا بسعر {Sar(price)}{subj}.",
            $"{tEn} sent you an offer for {Sar(price)}{subj}.",
            kind: "offer",
            idKey: "offerId",
            id: offerId,
            qalamRoute: $"offers/{offerId}",
            extra: new Dictionary<string, object?> { ["requestId"] = requestId });
    }

    public NotificationContent OfferUpdated(int offerId, int requestId, string? teacherName, decimal price)
    {
        NameOr(teacherName, "المعلّم", "the teacher", out var tAr, out var tEn);
        return Build(
            NotificationTypes.OfferUpdated,
            "تم تحديث العرض",
            "Offer updated",
            $"حدّث {tAr} العرض — السعر الآن {Sar(price)}.",
            $"{tEn} updated the offer — new price {Sar(price)}.",
            kind: "offer",
            idKey: "offerId",
            id: offerId,
            qalamRoute: $"offers/{offerId}",
            extra: new Dictionary<string, object?> { ["requestId"] = requestId });
    }

    public NotificationContent OfferWithdrawn(int offerId, int requestId, string? teacherName)
    {
        NameOr(teacherName, "المعلّم", "the teacher", out var tAr, out var tEn);
        return Build(
            NotificationTypes.OfferWithdrawn,
            "تم سحب العرض",
            "Offer withdrawn",
            $"سحب {tAr} عرضه.",
            $"{tEn} withdrew their offer.",
            kind: "offer",
            idKey: "offerId",
            id: offerId,
            qalamRoute: $"offers/{offerId}",
            extra: new Dictionary<string, object?> { ["requestId"] = requestId });
    }

    public NotificationContent OfferAccepted(int offerId, int requestId, string? studentName)
    {
        NameOr(studentName, "الطالب", "the student", out var sAr, out var sEn);
        return Build(
            NotificationTypes.OfferAccepted,
            "تم قبول عرضك",
            "Your offer was accepted",
            $"قبل {sAr} عرضك.",
            $"{sEn} accepted your offer.",
            kind: "offer",
            idKey: "offerId",
            id: offerId,
            qalamRoute: $"offers/{offerId}",
            extra: new Dictionary<string, object?> { ["requestId"] = requestId });
    }

    public NotificationContent OfferRejected(int offerId, int requestId, string? studentName, string? reason)
    {
        NameOr(studentName, "الطالب", "the student", out var sAr, out var sEn);
        var hasReason = !string.IsNullOrWhiteSpace(reason);
        return Build(
            NotificationTypes.OfferRejected,
            "تم رفض عرضك",
            "Your offer was rejected",
            hasReason ? $"رفض {sAr} العرض: {reason}" : $"رفض {sAr} العرض.",
            hasReason ? $"{sEn} rejected the offer: {reason}" : $"{sEn} rejected the offer.",
            kind: "offer",
            idKey: "offerId",
            id: offerId,
            qalamRoute: $"offers/{offerId}",
            extra: new Dictionary<string, object?> { ["requestId"] = requestId });
    }

    public NotificationContent OfferAutoRejected(int offerId, int requestId)
        => Build(
            NotificationTypes.OfferAutoRejected,
            "انتهت صلاحية العرض",
            "Offer expired",
            "انتهت صلاحية عرضك دون رد من الطالب.",
            "Your offer expired without a response from the student.",
            kind: "offer",
            idKey: "offerId",
            id: offerId,
            qalamRoute: $"offers/{offerId}",
            extra: new Dictionary<string, object?> { ["requestId"] = requestId });

    public NotificationContent OfferViewed(int offerId, int requestId, string? studentName)
    {
        NameOr(studentName, "الطالب", "the student", out var sAr, out var sEn);
        return Build(
            NotificationTypes.OfferViewed,
            "اطّلع الطالب على العرض",
            "Student viewed your offer",
            $"فتح {sAr} عرضك.",
            $"{sEn} viewed your offer.",
            kind: "offer",
            idKey: "offerId",
            id: offerId,
            qalamRoute: $"offers/{offerId}",
            extra: new Dictionary<string, object?> { ["requestId"] = requestId });
    }

    // ---------------- Enrollments ----------------

    public NotificationContent NewEnrollmentRequest(int enrollmentRequestId, string? studentName, string? courseTitle)
    {
        NameOr(studentName, "طالب", "A student", out var sAr, out var sEn);
        var course = string.IsNullOrWhiteSpace(courseTitle) ? "" : $" في {courseTitle}";
        var courseEn = string.IsNullOrWhiteSpace(courseTitle) ? "" : $" in {courseTitle}";
        return Build(
            NotificationTypes.NewEnrollmentRequest,
            "طلب تسجيل جديد",
            "New enrollment request",
            $"قدّم {sAr} طلب تسجيل{course}.",
            $"{sEn} requested enrollment{courseEn}.",
            kind: "enrollmentRequest",
            idKey: "enrollmentRequestId",
            id: enrollmentRequestId,
            qalamRoute: $"enrollmentRequests/{enrollmentRequestId}");
    }

    public NotificationContent EnrollmentRequestCancelled(int enrollmentRequestId, string? studentName, string? courseTitle)
    {
        NameOr(studentName, "الطالب", "the student", out var sAr, out var sEn);
        var course = string.IsNullOrWhiteSpace(courseTitle) ? "" : $" في {courseTitle}";
        var courseEn = string.IsNullOrWhiteSpace(courseTitle) ? "" : $" in {courseTitle}";
        return Build(
            NotificationTypes.EnrollmentRequestCancelled,
            "تم إلغاء طلب التسجيل",
            "Enrollment request cancelled",
            $"ألغى {sAr} طلب التسجيل{course}.",
            $"{sEn} cancelled their enrollment request{courseEn}.",
            kind: "enrollmentRequest",
            idKey: "enrollmentRequestId",
            id: enrollmentRequestId,
            qalamRoute: $"enrollmentRequests/{enrollmentRequestId}");
    }

    public NotificationContent EnrollmentApproved(int enrollmentId, string? courseTitle)
    {
        var course = string.IsNullOrWhiteSpace(courseTitle) ? "الدورة" : courseTitle;
        var courseEn = string.IsNullOrWhiteSpace(courseTitle) ? "the course" : courseTitle;
        return Build(
            NotificationTypes.EnrollmentApproved,
            "تمت الموافقة على التسجيل",
            "Enrollment approved",
            $"تمت الموافقة على تسجيلك في {course}. يمكنك الآن إتمام الدفع.",
            $"Your enrollment in {courseEn} was approved. You can now complete payment.",
            kind: "enrollment",
            idKey: "enrollmentId",
            id: enrollmentId,
            qalamRoute: $"enrollments/{enrollmentId}");
    }

    public NotificationContent EnrollmentRejected(int enrollmentRequestId, string? courseTitle, string? reason)
    {
        var course = string.IsNullOrWhiteSpace(courseTitle) ? "الدورة" : courseTitle;
        var courseEn = string.IsNullOrWhiteSpace(courseTitle) ? "the course" : courseTitle;
        var hasReason = !string.IsNullOrWhiteSpace(reason);
        return Build(
            NotificationTypes.EnrollmentRejected,
            "تم رفض طلب التسجيل",
            "Enrollment request rejected",
            hasReason ? $"رُفض طلب تسجيلك في {course}: {reason}" : $"رُفض طلب تسجيلك في {course}.",
            hasReason ? $"Your enrollment request in {courseEn} was rejected: {reason}" : $"Your enrollment request in {courseEn} was rejected.",
            kind: "enrollmentRequest",
            idKey: "enrollmentRequestId",
            id: enrollmentRequestId,
            qalamRoute: $"enrollmentRequests/{enrollmentRequestId}");
    }

    public NotificationContent EnrollmentCreated(int enrollmentId, string? studentName, string? courseTitle)
    {
        NameOr(studentName, "طالب", "A student", out var sAr, out var sEn);
        var course = string.IsNullOrWhiteSpace(courseTitle) ? "" : $" في {courseTitle}";
        var courseEn = string.IsNullOrWhiteSpace(courseTitle) ? "" : $" in {courseTitle}";
        return Build(
            NotificationTypes.EnrollmentCreated,
            "تسجيل جديد",
            "New enrollment",
            $"سجّل {sAr}{course}.",
            $"{sEn} enrolled{courseEn}.",
            kind: "enrollment",
            idKey: "enrollmentId",
            id: enrollmentId,
            qalamRoute: $"enrollments/{enrollmentId}");
    }

    public NotificationContent EnrollmentCancelled(int enrollmentId, string? studentName, string? courseTitle)
    {
        NameOr(studentName, "الطالب", "the student", out var sAr, out var sEn);
        var course = string.IsNullOrWhiteSpace(courseTitle) ? "" : $" في {courseTitle}";
        var courseEn = string.IsNullOrWhiteSpace(courseTitle) ? "" : $" in {courseTitle}";
        return Build(
            NotificationTypes.EnrollmentCancelled,
            "تم إلغاء التسجيل",
            "Enrollment cancelled",
            $"ألغى {sAr} تسجيله{course}.",
            $"{sEn} cancelled their enrollment{courseEn}.",
            kind: "enrollment",
            idKey: "enrollmentId",
            id: enrollmentId,
            qalamRoute: $"enrollments/{enrollmentId}");
    }

    public NotificationContent EnrollmentInviteAccepted(int enrollmentId, string? inviteeName, string? courseTitle)
    {
        NameOr(inviteeName, "المشارك", "the invitee", out var nAr, out var nEn);
        var course = string.IsNullOrWhiteSpace(courseTitle) ? "" : $" في {courseTitle}";
        var courseEn = string.IsNullOrWhiteSpace(courseTitle) ? "" : $" for {courseTitle}";
        return Build(
            NotificationTypes.EnrollmentInviteAccepted,
            "قبول دعوة المجموعة",
            "Group invite accepted",
            $"قبل {nAr} دعوتك{course}.",
            $"{nEn} accepted your group invite{courseEn}.",
            kind: "enrollment",
            idKey: "enrollmentId",
            id: enrollmentId,
            qalamRoute: $"enrollments/{enrollmentId}");
    }

    public NotificationContent EnrollmentInviteDeclined(int enrollmentId, string? inviteeName, string? courseTitle)
    {
        NameOr(inviteeName, "المشارك", "the invitee", out var nAr, out var nEn);
        var course = string.IsNullOrWhiteSpace(courseTitle) ? "" : $" في {courseTitle}";
        var courseEn = string.IsNullOrWhiteSpace(courseTitle) ? "" : $" for {courseTitle}";
        return Build(
            NotificationTypes.EnrollmentInviteDeclined,
            "رفض دعوة المجموعة",
            "Group invite declined",
            $"رفض {nAr} الدعوة{course}.",
            $"{nEn} declined the group invite{courseEn}.",
            kind: "enrollment",
            idKey: "enrollmentId",
            id: enrollmentId,
            qalamRoute: $"enrollments/{enrollmentId}");
    }

    public NotificationContent EnrollmentInviteCancelled(int enrollmentId, string? courseTitle)
    {
        var course = string.IsNullOrWhiteSpace(courseTitle) ? "" : $" في {courseTitle}";
        var courseEn = string.IsNullOrWhiteSpace(courseTitle) ? "" : $" for {courseTitle}";
        return Build(
            NotificationTypes.EnrollmentInviteCancelled,
            "تم إلغاء الدعوة",
            "Invite cancelled",
            $"ألغى منظّم المجموعة دعوتك{course}.",
            $"The group organizer cancelled your invite{courseEn}.",
            kind: "enrollment",
            idKey: "enrollmentId",
            id: enrollmentId,
            qalamRoute: $"enrollments/{enrollmentId}");
    }

    public NotificationContent EnrollmentPaymentReminder(int enrollmentId, string? courseTitle, decimal amountDue)
    {
        var course = string.IsNullOrWhiteSpace(courseTitle) ? "الدورة" : courseTitle;
        var courseEn = string.IsNullOrWhiteSpace(courseTitle) ? "the course" : courseTitle;
        return Build(
            NotificationTypes.EnrollmentPaymentReminder,
            "تذكير بالدفع",
            "Payment reminder",
            $"يتبقى {Sar(amountDue)} لإتمام تسجيلك في {course}.",
            $"{Sar(amountDue)} remaining to complete your enrollment in {courseEn}.",
            kind: "enrollment",
            idKey: "enrollmentId",
            id: enrollmentId,
            qalamRoute: $"enrollments/{enrollmentId}");
    }

    // ---------------- Payments ----------------

    public NotificationContent PaymentSucceededForStudent(int enrollmentId, string? courseTitle, decimal amount)
    {
        var course = string.IsNullOrWhiteSpace(courseTitle) ? "الدورة" : courseTitle;
        var courseEn = string.IsNullOrWhiteSpace(courseTitle) ? "the course" : courseTitle;
        return Build(
            NotificationTypes.PaymentSucceeded,
            "تم استلام الدفع",
            "Payment received",
            $"تم خصم {Sar(amount)} لتسجيلك في {course}.",
            $"{Sar(amount)} was charged for your enrollment in {courseEn}.",
            kind: "enrollment",
            idKey: "enrollmentId",
            id: enrollmentId,
            qalamRoute: $"enrollments/{enrollmentId}");
    }

    public NotificationContent PaymentSucceededForTeacher(int enrollmentId, string? studentName, string? courseTitle, decimal amount)
    {
        NameOr(studentName, "طالب", "A student", out var sAr, out var sEn);
        var course = string.IsNullOrWhiteSpace(courseTitle) ? "" : $" في {courseTitle}";
        var courseEn = string.IsNullOrWhiteSpace(courseTitle) ? "" : $" for {courseTitle}";
        return Build(
            NotificationTypes.PaymentSucceeded,
            "تم استلام دفعة",
            "Payment received",
            $"دفع {sAr} {Sar(amount)}{course}.",
            $"{sEn} paid {Sar(amount)}{courseEn}.",
            kind: "enrollment",
            idKey: "enrollmentId",
            id: enrollmentId,
            qalamRoute: $"enrollments/{enrollmentId}");
    }

    public NotificationContent PaymentFailed(int enrollmentId, string? courseTitle, string? reason)
    {
        var course = string.IsNullOrWhiteSpace(courseTitle) ? "الدورة" : courseTitle;
        var courseEn = string.IsNullOrWhiteSpace(courseTitle) ? "the course" : courseTitle;
        var hasReason = !string.IsNullOrWhiteSpace(reason);
        return Build(
            NotificationTypes.PaymentFailed,
            "فشل الدفع",
            "Payment failed",
            hasReason ? $"فشلت عملية الدفع لـ {course}: {reason}" : $"فشلت عملية الدفع لـ {course}.",
            hasReason ? $"Payment for {courseEn} failed: {reason}" : $"Payment for {courseEn} failed.",
            kind: "enrollment",
            idKey: "enrollmentId",
            id: enrollmentId,
            qalamRoute: $"enrollments/{enrollmentId}");
    }

    public NotificationContent WalletToppedUp(decimal amount)
        => Build(
            NotificationTypes.WalletToppedUp,
            "تم شحن المحفظة",
            "Wallet topped up",
            $"تم إضافة {Sar(amount)} إلى محفظتك.",
            $"{Sar(amount)} was added to your wallet.",
            kind: "wallet",
            idKey: "walletId",
            id: 0,
            qalamRoute: "wallet");

    // ---------------- Sessions ----------------

    public NotificationContent SessionStarted(int sessionId, string? courseTitle)
    {
        var course = string.IsNullOrWhiteSpace(courseTitle) ? "جلستك" : courseTitle;
        var courseEn = string.IsNullOrWhiteSpace(courseTitle) ? "your session" : courseTitle;
        return Build(
            NotificationTypes.SessionStarted,
            "بدأت الجلسة",
            "Session started",
            $"بدأت جلسة {course} الآن.",
            $"Your session for {courseEn} has started.",
            kind: "session",
            idKey: "sessionId",
            id: sessionId,
            qalamRoute: $"sessions/{sessionId}");
    }

    public NotificationContent SessionCompleted(int sessionId, string? courseTitle)
    {
        var course = string.IsNullOrWhiteSpace(courseTitle) ? "الجلسة" : courseTitle;
        var courseEn = string.IsNullOrWhiteSpace(courseTitle) ? "the session" : courseTitle;
        return Build(
            NotificationTypes.SessionCompleted,
            "اكتملت الجلسة",
            "Session completed",
            $"اكتملت جلسة {course}. يسعدنا سماع رأيك.",
            $"Your session for {courseEn} is complete. We'd love your feedback.",
            kind: "session",
            idKey: "sessionId",
            id: sessionId,
            qalamRoute: $"sessions/{sessionId}");
    }

    public NotificationContent SessionRescheduled(int sessionId, string? courseTitle, DateTime newStartsAt)
    {
        var course = string.IsNullOrWhiteSpace(courseTitle) ? "الجلسة" : courseTitle;
        var courseEn = string.IsNullOrWhiteSpace(courseTitle) ? "the session" : courseTitle;
        var when = newStartsAt.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
        return Build(
            NotificationTypes.SessionRescheduled,
            "تم تغيير موعد الجلسة",
            "Session rescheduled",
            $"تم نقل جلسة {course} إلى {when}.",
            $"{courseEn} was rescheduled to {when}.",
            kind: "session",
            idKey: "sessionId",
            id: sessionId,
            qalamRoute: $"sessions/{sessionId}");
    }

    public NotificationContent SessionCancelledByTeacher(int sessionId, string? courseTitle, string? reason)
    {
        var course = string.IsNullOrWhiteSpace(courseTitle) ? "الجلسة" : courseTitle;
        var courseEn = string.IsNullOrWhiteSpace(courseTitle) ? "the session" : courseTitle;
        var hasReason = !string.IsNullOrWhiteSpace(reason);
        return Build(
            NotificationTypes.SessionCancelled,
            "تم إلغاء الجلسة",
            "Session cancelled",
            hasReason ? $"ألغى المعلّم جلسة {course}: {reason}" : $"ألغى المعلّم جلسة {course}.",
            hasReason ? $"The teacher cancelled {courseEn}: {reason}" : $"The teacher cancelled {courseEn}.",
            kind: "session",
            idKey: "sessionId",
            id: sessionId,
            qalamRoute: $"sessions/{sessionId}");
    }

    public NotificationContent SessionCancelledByAdmin(int sessionId, string? courseTitle, string? reason)
    {
        var course = string.IsNullOrWhiteSpace(courseTitle) ? "الجلسة" : courseTitle;
        var courseEn = string.IsNullOrWhiteSpace(courseTitle) ? "the session" : courseTitle;
        var hasReason = !string.IsNullOrWhiteSpace(reason);
        return Build(
            NotificationTypes.SessionCancelledByAdmin,
            "تم إلغاء الجلسة",
            "Session cancelled",
            hasReason ? $"ألغت الإدارة جلسة {course}: {reason}" : $"ألغت الإدارة جلسة {course}.",
            hasReason ? $"Qalam cancelled {courseEn}: {reason}" : $"Qalam cancelled {courseEn}.",
            kind: "session",
            idKey: "sessionId",
            id: sessionId,
            qalamRoute: $"sessions/{sessionId}");
    }

    public NotificationContent SessionReminder24h(int sessionId, string? courseTitle, DateTime startsAt)
    {
        var course = string.IsNullOrWhiteSpace(courseTitle) ? "جلستك" : courseTitle;
        var courseEn = string.IsNullOrWhiteSpace(courseTitle) ? "your session" : courseTitle;
        var when = startsAt.ToString("HH:mm", CultureInfo.InvariantCulture);
        return Build(
            NotificationTypes.SessionReminder,
            "تذكير: جلستك غدًا",
            "Reminder: session tomorrow",
            $"جلسة {course} غدًا الساعة {when}.",
            $"{courseEn} is tomorrow at {when}.",
            kind: "session",
            idKey: "sessionId",
            id: sessionId,
            qalamRoute: $"sessions/{sessionId}");
    }

    public NotificationContent SessionStartingSoon(int sessionId, string? courseTitle, DateTime startsAt)
    {
        var course = string.IsNullOrWhiteSpace(courseTitle) ? "جلستك" : courseTitle;
        var courseEn = string.IsNullOrWhiteSpace(courseTitle) ? "your session" : courseTitle;
        var when = startsAt.ToString("HH:mm", CultureInfo.InvariantCulture);
        return Build(
            NotificationTypes.SessionStartingSoon,
            "تبدأ الجلسة قريبًا",
            "Session starting soon",
            $"تبدأ جلسة {course} الساعة {when}.",
            $"{courseEn} starts at {when}.",
            kind: "session",
            idKey: "sessionId",
            id: sessionId,
            qalamRoute: $"sessions/{sessionId}");
    }

    public NotificationContent SessionAttendanceUpdated(int sessionId, string? courseTitle, string attendanceStatus)
    {
        var course = string.IsNullOrWhiteSpace(courseTitle) ? "الجلسة" : courseTitle;
        var courseEn = string.IsNullOrWhiteSpace(courseTitle) ? "the session" : courseTitle;
        return Build(
            NotificationTypes.SessionAttendanceUpdated,
            "تم تحديث الحضور",
            "Attendance updated",
            $"تم تسجيل حضورك في {course} كـ {attendanceStatus}.",
            $"Your attendance for {courseEn} was recorded as {attendanceStatus}.",
            kind: "session",
            idKey: "sessionId",
            id: sessionId,
            qalamRoute: $"sessions/{sessionId}");
    }

    public NotificationContent FeedbackReceived(int sessionId, string? studentName, string? courseTitle, decimal rating)
    {
        NameOr(studentName, "الطالب", "a student", out var sAr, out var sEn);
        var course = string.IsNullOrWhiteSpace(courseTitle) ? "" : $" في {courseTitle}";
        var courseEn = string.IsNullOrWhiteSpace(courseTitle) ? "" : $" for {courseTitle}";
        var r = rating.ToString("0.#", CultureInfo.InvariantCulture);
        return Build(
            NotificationTypes.FeedbackReceived,
            "تقييم جديد",
            "New feedback",
            $"ترك {sAr} تقييمًا {r}/5{course}.",
            $"{sEn} left you a {r}/5 rating{courseEn}.",
            kind: "session",
            idKey: "sessionId",
            id: sessionId,
            qalamRoute: $"sessions/{sessionId}");
    }

    // ---------------- Complaints ----------------

    public NotificationContent ComplaintFiled(int complaintId, int sessionId, string? studentName)
    {
        NameOr(studentName, "الطالب", "A student", out var sAr, out var sEn);
        return Build(
            NotificationTypes.ComplaintFiled,
            "شكوى جديدة",
            "Complaint filed",
            $"قدّم {sAr} شكوى تتعلق بجلستك.",
            $"{sEn} filed a complaint about your session.",
            kind: "complaint",
            idKey: "complaintId",
            id: complaintId,
            qalamRoute: $"sessions/{sessionId}",
            extra: new Dictionary<string, object?> { ["sessionId"] = sessionId });
    }

    public NotificationContent ComplaintResolved(int complaintId, int sessionId, string? decision)
    {
        var hasDecision = !string.IsNullOrWhiteSpace(decision);
        return Build(
            NotificationTypes.ComplaintResolved,
            "تمّت معالجة الشكوى",
            "Complaint resolved",
            hasDecision ? $"تمّت معالجة الشكوى: {decision}" : "تمّت معالجة الشكوى.",
            hasDecision ? $"The complaint was resolved: {decision}" : "The complaint was resolved.",
            kind: "complaint",
            idKey: "complaintId",
            id: complaintId,
            qalamRoute: $"sessions/{sessionId}",
            extra: new Dictionary<string, object?> { ["sessionId"] = sessionId });
    }

    public NotificationContent ComplaintResponseRequested(int complaintId, int sessionId)
        => Build(
            NotificationTypes.ComplaintResponseRequested,
            "مطلوب الرد على شكوى",
            "Complaint response needed",
            "طلبت الإدارة ردك على شكوى تتعلق بإحدى جلساتك.",
            "Qalam admin asked for your response to a complaint on one of your sessions.",
            kind: "complaint",
            idKey: "complaintId",
            id: complaintId,
            qalamRoute: $"sessions/{sessionId}",
            extra: new Dictionary<string, object?> { ["sessionId"] = sessionId });

    public NotificationContent ComplaintTeacherResponded(int complaintId, int sessionId)
        => Build(
            NotificationTypes.ComplaintTeacherResponded,
            "ردّ المعلّم على الشكوى",
            "Teacher responded",
            "ردّ المعلّم على الشكوى. سيراجع الفريق الحالة.",
            "The teacher responded to the complaint. Our team is reviewing it.",
            kind: "complaint",
            idKey: "complaintId",
            id: complaintId,
            qalamRoute: $"sessions/{sessionId}",
            extra: new Dictionary<string, object?> { ["sessionId"] = sessionId });

    // ---------------- Earnings ----------------

    public NotificationContent EarningReleased(int sessionId, decimal amount)
        => Build(
            NotificationTypes.EarningReleased,
            "تم تحرير الأرباح",
            "Earnings released",
            $"تم تحرير {Sar(amount)} من أرباح الجلسة.",
            $"{Sar(amount)} in session earnings has been released.",
            kind: "session",
            idKey: "sessionId",
            id: sessionId,
            qalamRoute: $"sessions/{sessionId}");

    public NotificationContent EarningVoided(int sessionId, decimal amount, string? reason)
    {
        var hasReason = !string.IsNullOrWhiteSpace(reason);
        return Build(
            NotificationTypes.EarningVoided,
            "تم إلغاء الأرباح",
            "Earnings voided",
            hasReason ? $"تم إلغاء {Sar(amount)} من أرباح الجلسة: {reason}" : $"تم إلغاء {Sar(amount)} من أرباح الجلسة.",
            hasReason ? $"{Sar(amount)} in session earnings was voided: {reason}" : $"{Sar(amount)} in session earnings was voided.",
            kind: "session",
            idKey: "sessionId",
            id: sessionId,
            qalamRoute: $"sessions/{sessionId}");
    }

    public NotificationContent EarningHeld(int sessionId, decimal amount, string? reason)
    {
        var hasReason = !string.IsNullOrWhiteSpace(reason);
        return Build(
            NotificationTypes.EarningHeld,
            "تم تعليق الأرباح",
            "Earnings on hold",
            hasReason ? $"تم تعليق {Sar(amount)} من أرباح الجلسة: {reason}" : $"تم تعليق {Sar(amount)} من أرباح الجلسة.",
            hasReason ? $"{Sar(amount)} in session earnings is on hold: {reason}" : $"{Sar(amount)} in session earnings is on hold.",
            kind: "session",
            idKey: "sessionId",
            id: sessionId,
            qalamRoute: $"sessions/{sessionId}");
    }

    // ---------------- Admin -> Teacher moderation ----------------

    public NotificationContent TeacherAccountActivated()
        => Build(
            NotificationTypes.TeacherAccountActivated,
            "تم تفعيل حسابك",
            "Your account is now active",
            "تم تفعيل حسابك على قلم. يمكنك الآن استقبال الطلاب.",
            "Your Qalam account is now active. You can start accepting students.",
            kind: "teacher",
            idKey: "teacherId",
            id: 0,
            qalamRoute: "profile");

    public NotificationContent TeacherAccountBlocked(string? reason)
    {
        var hasReason = !string.IsNullOrWhiteSpace(reason);
        return Build(
            NotificationTypes.TeacherAccountBlocked,
            "تم تعليق حسابك",
            "Your account is suspended",
            hasReason ? $"تم تعليق حسابك: {reason}" : "تم تعليق حسابك. تواصل مع الدعم للمزيد.",
            hasReason ? $"Your account was suspended: {reason}" : "Your account has been suspended. Contact support for details.",
            kind: "teacher",
            idKey: "teacherId",
            id: 0,
            qalamRoute: "profile");
    }

    public NotificationContent TeacherAccountUnblocked()
        => Build(
            NotificationTypes.TeacherAccountUnblocked,
            "تم استعادة حسابك",
            "Your account is restored",
            "تم رفع التعليق عن حسابك ويمكنك العودة للعمل.",
            "Your account suspension has been lifted. You're back in action.",
            kind: "teacher",
            idKey: "teacherId",
            id: 0,
            qalamRoute: "profile");

    public NotificationContent TeacherDocumentApproved(int documentId, string? documentLabel)
    {
        var label = string.IsNullOrWhiteSpace(documentLabel) ? "الوثيقة" : documentLabel;
        var labelEn = string.IsNullOrWhiteSpace(documentLabel) ? "the document" : documentLabel;
        return Build(
            NotificationTypes.TeacherDocumentApproved,
            "تمت الموافقة على الوثيقة",
            "Document approved",
            $"تمت الموافقة على {label}.",
            $"{labelEn} was approved.",
            kind: "teacher",
            idKey: "documentId",
            id: documentId,
            qalamRoute: "profile");
    }

    public NotificationContent TeacherDocumentRejected(int documentId, string? documentLabel, string? reason)
    {
        var label = string.IsNullOrWhiteSpace(documentLabel) ? "الوثيقة" : documentLabel;
        var labelEn = string.IsNullOrWhiteSpace(documentLabel) ? "the document" : documentLabel;
        var hasReason = !string.IsNullOrWhiteSpace(reason);
        return Build(
            NotificationTypes.TeacherDocumentRejected,
            "تم رفض الوثيقة",
            "Document rejected",
            hasReason ? $"تم رفض {label}: {reason}" : $"تم رفض {label}. يرجى إعادة رفع نسخة محدّثة.",
            hasReason ? $"{labelEn} was rejected: {reason}" : $"{labelEn} was rejected. Please re-upload a corrected version.",
            kind: "teacher",
            idKey: "documentId",
            id: documentId,
            qalamRoute: "profile");
    }

    public NotificationContent TeacherDomainApproved(int domainId, string? domainName)
    {
        var name = string.IsNullOrWhiteSpace(domainName) ? "المجال" : domainName;
        var nameEn = string.IsNullOrWhiteSpace(domainName) ? "the domain" : domainName;
        return Build(
            NotificationTypes.TeacherDomainApproved,
            "تمت الموافقة على مجالك",
            "Domain approved",
            $"تمت الموافقة على التدريس في {name}.",
            $"You've been approved to teach {nameEn}.",
            kind: "teacher",
            idKey: "domainId",
            id: domainId,
            qalamRoute: "profile");
    }

    public NotificationContent TeacherDomainQuestionsApproved(int domainId, string? domainName)
    {
        var name = string.IsNullOrWhiteSpace(domainName) ? "المجال" : domainName;
        var nameEn = string.IsNullOrWhiteSpace(domainName) ? "the domain" : domainName;
        return Build(
            NotificationTypes.TeacherDomainQuestionsApproved,
            "اجتياز أسئلة المجال",
            "Domain questions approved",
            $"اجتزت أسئلة {name}.",
            $"You passed the {nameEn} qualification questions.",
            kind: "teacher",
            idKey: "domainId",
            id: domainId,
            qalamRoute: "profile");
    }

    public NotificationContent TeacherDomainQuestionsRejected(int domainId, string? domainName, string? reason)
    {
        var name = string.IsNullOrWhiteSpace(domainName) ? "المجال" : domainName;
        var nameEn = string.IsNullOrWhiteSpace(domainName) ? "the domain" : domainName;
        var hasReason = !string.IsNullOrWhiteSpace(reason);
        return Build(
            NotificationTypes.TeacherDomainQuestionsRejected,
            "رفض أسئلة المجال",
            "Domain questions rejected",
            hasReason ? $"رُفضت إجاباتك في {name}: {reason}" : $"رُفضت إجاباتك في {name}. يمكنك المحاولة مرة أخرى.",
            hasReason ? $"Your answers for {nameEn} were rejected: {reason}" : $"Your answers for {nameEn} were rejected. You can try again.",
            kind: "teacher",
            idKey: "domainId",
            id: domainId,
            qalamRoute: "profile");
    }

    public NotificationContent TeacherDomainRevoked(int domainId, string? domainName)
    {
        var name = string.IsNullOrWhiteSpace(domainName) ? "المجال" : domainName;
        var nameEn = string.IsNullOrWhiteSpace(domainName) ? "the domain" : domainName;
        return Build(
            NotificationTypes.TeacherDomainRevoked,
            "تم إلغاء الموافقة على المجال",
            "Domain approval revoked",
            $"تم إلغاء الموافقة على التدريس في {name}.",
            $"Your approval to teach {nameEn} was revoked.",
            kind: "teacher",
            idKey: "domainId",
            id: domainId,
            qalamRoute: "profile");
    }

    public NotificationContent TeacherWarned(int sessionId, string? reason)
    {
        var hasReason = !string.IsNullOrWhiteSpace(reason);
        return Build(
            NotificationTypes.TeacherWarned,
            "تحذير من الإدارة",
            "Warning from admin",
            hasReason ? $"تلقّيت تحذيرًا بشأن إحدى جلساتك: {reason}" : "تلقّيت تحذيرًا بشأن إحدى جلساتك.",
            hasReason ? $"You received a warning about one of your sessions: {reason}" : "You received a warning about one of your sessions.",
            kind: "session",
            idKey: "sessionId",
            id: sessionId,
            qalamRoute: $"sessions/{sessionId}");
    }

    public NotificationContent TeacherBlockedFromSession(int sessionId, string? reason)
    {
        var hasReason = !string.IsNullOrWhiteSpace(reason);
        return Build(
            NotificationTypes.TeacherBlockedFromSession,
            "تم استبعادك من الجلسة",
            "Removed from session",
            hasReason ? $"تم استبعادك من الجلسة: {reason}" : "تم استبعادك من الجلسة.",
            hasReason ? $"You were removed from the session: {reason}" : "You were removed from the session.",
            kind: "session",
            idKey: "sessionId",
            id: sessionId,
            qalamRoute: $"sessions/{sessionId}");
    }
}
