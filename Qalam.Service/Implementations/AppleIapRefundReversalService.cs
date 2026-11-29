using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Qalam.Data.Entity.Common.Enums;
using Qalam.Data.Entity.Packages;
using Qalam.Data.Entity.Payment;
using Qalam.Infrastructure.Abstracts;
using Qalam.Infrastructure.context;
using Qalam.Service.Abstracts;

namespace Qalam.Service.Implementations;

/// <inheritdoc />
public sealed class AppleIapRefundReversalService : IAppleIapRefundReversalService
{
    private const string ReasonCode = "APPLE_IAP_REFUND";

    private readonly ApplicationDBContext _db;
    private readonly IPaymentRepository _paymentRepo;
    private readonly IStudentWalletService _walletService;
    private readonly ILogger<AppleIapRefundReversalService> _logger;

    public AppleIapRefundReversalService(
        ApplicationDBContext db,
        IPaymentRepository paymentRepo,
        IStudentWalletService walletService,
        ILogger<AppleIapRefundReversalService> logger)
    {
        _db = db;
        _paymentRepo = paymentRepo;
        _walletService = walletService;
        _logger = logger;
    }

    public async Task ReverseAsync(int paymentId, CancellationToken cancellationToken = default)
    {
        var payment = await _paymentRepo.GetByIdWithItemsAsync(paymentId, cancellationToken);
        if (payment == null)
        {
            _logger.LogWarning("Apple IAP refund reversal: payment {Id} not found", paymentId);
            return;
        }

        foreach (var item in payment.PaymentItems.ToList())
        {
            switch (item.ItemType)
            {
                case PaymentItemType.WalletTopUp:
                    await ReverseWalletTopUpAsync(payment, item, cancellationToken);
                    break;

                case PaymentItemType.CourseEnrollment:
                    await ReverseCourseEnrollmentAsync(item.ReferenceId, cancellationToken);
                    break;

                case PaymentItemType.PackageSubscription:
                    await ReversePackageSubscriptionAsync(item.ReferenceId, cancellationToken);
                    break;

                default:
                    _logger.LogInformation(
                        "Apple IAP refund reversal: payment {PaymentId} item {Type} has no reversal path",
                        payment.Id, item.ItemType);
                    break;
            }
        }
    }

    private async Task ReverseWalletTopUpAsync(Payment payment, PaymentItem item, CancellationToken ct)
    {
        // Find the original top-up transaction so we can link the Reversal back to it.
        var originalTx = await _db.WalletTransactions
            .AsNoTracking()
            .Where(t => t.PaymentId == payment.Id && t.Type == WalletTransactionType.TopUp)
            .OrderByDescending(t => t.Id)
            .FirstOrDefaultAsync(ct);

        var result = await _walletService.DebitAsync(new WalletEntryRequest
        {
            UserId = payment.PayerUserId,
            Amount = item.Amount,
            Type = WalletTransactionType.Reversal,
            PaymentId = payment.Id,
            ReversesTransactionId = originalTx?.Id,
            Description = "Apple refund reversal",
            ReasonCode = ReasonCode,
        }, ct);

        if (!result.Succeeded)
        {
            // Insufficient balance = user already spent the credits. Apple still refunded them;
            // the ledger goes into an unreconciled state for admin follow-up.
            _logger.LogError(
                "Apple IAP refund reversal: wallet debit failed for payment {PaymentId} ({Code}). Admin follow-up required.",
                payment.Id, result.ErrorCode);
        }
    }

    private async Task ReverseCourseEnrollmentAsync(int enrollmentId, CancellationToken ct)
    {
        var enrollment = await _db.Enrollments
            .Include(e => e.Participants)
            .FirstOrDefaultAsync(e => e.Id == enrollmentId, ct);

        if (enrollment == null)
        {
            _logger.LogWarning("Apple IAP refund reversal: enrollment {Id} not found", enrollmentId);
            return;
        }

        if (enrollment.EnrollmentStatus == EnrollmentStatus.Cancelled)
            return;

        enrollment.EnrollmentStatus = EnrollmentStatus.Cancelled;
        enrollment.CancelledAt = DateTime.UtcNow;
        enrollment.CancelledByUserId = null; // Apple-initiated, not a user action.

        foreach (var participant in enrollment.Participants)
            participant.PaymentStatus = PaymentStatus.Refunded;

        await _db.SaveChangesAsync(ct);
    }

    private async Task ReversePackageSubscriptionAsync(int subscriptionId, CancellationToken ct)
    {
        var subscription = await _db.PackageSubscriptions
            .Include(s => s.Enrollments).ThenInclude(e => e.Participants)
            .FirstOrDefaultAsync(s => s.Id == subscriptionId, ct);

        if (subscription == null)
        {
            _logger.LogWarning("Apple IAP refund reversal: package subscription {Id} not found", subscriptionId);
            return;
        }

        if (subscription.Status is PackageSubscriptionStatus.Cancelled or PackageSubscriptionStatus.Expired)
            return;

        subscription.Status = PackageSubscriptionStatus.Cancelled;
        subscription.UpdatedAt = DateTime.UtcNow;

        foreach (var enrollment in subscription.Enrollments)
        {
            if (enrollment.EnrollmentStatus != EnrollmentStatus.Cancelled)
            {
                enrollment.EnrollmentStatus = EnrollmentStatus.Cancelled;
                enrollment.CancelledAt = subscription.UpdatedAt;
                enrollment.CancelledByUserId = null;
                foreach (var participant in enrollment.Participants)
                    participant.PaymentStatus = PaymentStatus.Refunded;
            }
        }

        await _db.SaveChangesAsync(ct);
    }
}
