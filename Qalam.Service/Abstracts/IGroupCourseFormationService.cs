namespace Qalam.Service.Abstracts;

/// <summary>
/// Open Group cohort formation transitions: confirm when the minimum paid enrollments is reached,
/// and dissolve + refund when the registration deadline passes under the minimum. Called inline
/// after a successful payment (<c>PaymentConfirmationService</c>) and from the periodic
/// <c>GroupCourseLifecycleService</c> sweep.
/// </summary>
public interface IGroupCourseFormationService
{
    /// <summary>
    /// Confirms the cohort if it is Forming and the paid enrollment count has reached MinStudents.
    /// Idempotent: a no-op (returns false) when the course is not an open group, not Forming, or
    /// still below the minimum. Returns true when it transitions to Confirmed.
    /// </summary>
    Task<bool> TryConfirmAsync(int courseId, CancellationToken ct = default);

    /// <summary>
    /// Dissolves a Forming open group cohort whose registration deadline has passed while below
    /// MinStudents: cancels the cohort sessions, cancels every enrollment, and refunds every paid
    /// one via <c>IRefundService</c>. If the paid count has actually reached the minimum this
    /// confirms instead. Returns true when it cancelled (or confirmed) the cohort.
    /// </summary>
    Task<bool> SettleAtDeadlineAsync(int courseId, DateTime nowUtc, CancellationToken ct = default);
}
