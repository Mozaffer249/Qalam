namespace Qalam.Data.Entity.Common.Enums;

/// <summary>
/// حالة الدورة
/// </summary>
public enum CourseStatus
{
    Draft = 1,
    Published = 2,
    Paused = 3
}

/// <summary>
/// حالة التسجيل
/// </summary>
public enum EnrollmentStatus
{
    PendingPayment = 1,
    Active = 2,
    Completed = 3,
    Cancelled = 4
}

/// <summary>
/// حالة تأكيد عضو المجموعة
/// </summary>
public enum GroupMemberConfirmationStatus
{
    Pending = 1,
    Confirmed = 2,
    Rejected = 3,
    Cancelled = 4
}

/// <summary>
/// نوع عضو المجموعة (طالب المالك أو مدعو)
/// </summary>
public enum GroupMemberType
{
    Own = 1,
    Invited = 2
}

/// <summary>
/// شكل التسجيل: فردي أو جماعي (بدعوة) أو مجموعة مفتوحة
/// </summary>
public enum EnrollmentKind
{
    Individual = 1,
    Group = 2,
    /// <summary>
    /// Open group course: each student enrolls and pays independently, sharing a fixed cohort schedule.
    /// One Enrollment per student (LeaderStudentId null, single participant).
    /// </summary>
    OpenGroup = 3
}

/// <summary>
/// حالة تكوّن مجموعة الدورة المفتوحة (open group cohort formation).
/// NotApplicable for individual / invitation-group courses.
/// </summary>
public enum GroupFormationStatus
{
    NotApplicable = 0,
    /// <summary>Accepting enrollments; minimum paid count not yet reached.</summary>
    Forming = 1,
    /// <summary>Minimum paid enrollments reached; cohort is going ahead.</summary>
    Confirmed = 2,
    /// <summary>Registration deadline passed under the minimum; cohort dissolved and refunded.</summary>
    Cancelled = 3
}

/// <summary>
/// حالة الجلسة الجماعية المشتركة (canonical cohort session for an open group course).
/// </summary>
public enum CourseGroupSessionStatus
{
    /// <summary>Cohort not yet confirmed — session is not joinable.</summary>
    PendingConfirmation = 1,
    Scheduled = 2,
    InProgress = 3,
    Completed = 4,
    Cancelled = 5
}

/// <summary>
/// مصدر التسجيل: من طلب دورة (السيناريو الأول) أو من طلب جلسات مفتوح (السيناريو الثاني)
/// </summary>
public enum EnrollmentSource
{
    CourseRequest = 1,
    SessionRequest = 2
}

/// <summary>
/// نوع رسالة محادثة التسجيل
/// </summary>
public enum EnrollmentMessageType
{
    Text = 1,
    System = 2
}
