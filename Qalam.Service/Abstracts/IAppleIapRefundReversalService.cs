using Qalam.Data.Entity.Payment;

namespace Qalam.Service.Abstracts;

/// <summary>
/// Applies the domain-side effects of an Apple-initiated refund (REFUND / REVOKE):
/// debit the wallet for a refunded top-up, cancel a refunded course enrollment,
/// cancel a refunded package subscription + its enrollments.
/// </summary>
/// <remarks>
/// Apple returns the money directly to the customer, so no wallet credit is issued —
/// this service only reverses the access the original IAP granted.
/// </remarks>
public interface IAppleIapRefundReversalService
{
    Task ReverseAsync(int paymentId, CancellationToken cancellationToken = default);
}
