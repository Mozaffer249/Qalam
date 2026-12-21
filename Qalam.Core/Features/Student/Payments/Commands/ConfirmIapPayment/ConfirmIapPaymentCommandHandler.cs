using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using Qalam.Core.Bases;
using Qalam.Core.Resources.Shared;
using System.Globalization;
using Qalam.Data.DTOs.Payment;
using Qalam.Data.Entity.Common.Enums;
using Qalam.Data.Entity.Payment;
using Qalam.Data.Helpers;
using Qalam.Infrastructure.Abstracts;
using Qalam.Service.Abstracts;
using Qalam.Service.Packages;

namespace Qalam.Core.Features.Student.Payments.Commands.ConfirmIapPayment;

public class ConfirmIapPaymentCommandHandler : ResponseHandler,
    IRequestHandler<ConfirmIapPaymentCommand, Response<PaymentResultDto>>
{
    private readonly IEnrollmentParticipantRepository _participantRepo;
    private readonly IPaymentRepository _paymentRepo;
    private readonly IAppleIapService _iap;
    private readonly IPaymentConfirmationService _confirmationService;
    private readonly IStudentWalletService _walletService;
    private readonly PackageSubscriptionService _packageSubscriptions;
    private readonly PaymentSettings _paymentSettings;
    private readonly AppleIapSettings _iapSettings;

    public ConfirmIapPaymentCommandHandler(
        IEnrollmentParticipantRepository participantRepo,
        IPaymentRepository paymentRepo,
        IAppleIapService iap,
        IPaymentConfirmationService confirmationService,
        IStudentWalletService walletService,
        PackageSubscriptionService packageSubscriptions,
        IOptions<PaymentSettings> paymentSettings,
        IOptions<AppleIapSettings> iapSettings,
        IStringLocalizer<SharedResources> localizer) : base(localizer)
    {
        _participantRepo = participantRepo;
        _paymentRepo = paymentRepo;
        _iap = iap;
        _confirmationService = confirmationService;
        _walletService = walletService;
        _packageSubscriptions = packageSubscriptions;
        _paymentSettings = paymentSettings.Value;
        _iapSettings = iapSettings.Value;
    }

    public async Task<Response<PaymentResultDto>> Handle(
        ConfirmIapPaymentCommand request,
        CancellationToken cancellationToken)
    {
        var dto = request.Data;

        // ── 1. Validate the transaction token ──────────────────────────────
        if (!_iap.TryParseTransactionToken(dto.TransactionToken, out var claims))
            return BadRequest<PaymentResultDto>("Invalid or expired transaction token.");

        if (claims.UserId != request.UserId)
            return BadRequest<PaymentResultDto>("Transaction token was issued for a different user.");

        // ── 2. Idempotency short-circuit ───────────────────────────────────
        // If this transactionId was already confirmed, return the existing outcome without
        // re-running the Apple API verification or the activation path.
        var existing = await _paymentRepo.GetByProviderTransactionIdAsync(dto.TransactionId, cancellationToken);
        if (existing != null && existing.PaymentProvider == AppleIapSettings.ProviderName)
        {
            if (existing.PayerUserId != request.UserId)
                return BadRequest<PaymentResultDto>("Transaction belongs to a different user.");

            var replay = await _confirmationService.ConfirmAsync(existing.Id, cancellationToken);
            return replay.Succeeded
                ? Success(entity: replay.Result!)
                : BadRequest<PaymentResultDto>(replay.ErrorMessage ?? "Payment confirmation failed.");
        }

        // ── 3. Load + authorize the target ──────────────────────────────────
        var targetLoad = await LoadTargetAsync(claims, request.UserId, cancellationToken);
        if (!targetLoad.Succeeded)
            return targetLoad.Error!;

        // ── 4. Verify the Apple transaction (skipped when IAP is disabled) ──
        if (_iapSettings.Enabled)
        {
            var info = await _iap.VerifyTransactionAsync(dto.TransactionId, cancellationToken);

            if (info == null && _iapSettings.TrustIntentTokenInSandbox && _iapSettings.UseSandbox)
            {
                info = new AppleTransactionInfo
                {
                    BundleId = _iapSettings.BundleId,
                    ProductId = claims.ProductId,
                    ApplicationUsername = dto.TransactionToken,
                    Environment = "Sandbox",
                    PurchaseDateMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                    TransactionId = dto.TransactionId,
                };
            }

            if (info == null)
                return BadRequest<PaymentResultDto>(
                    "Apple transaction verification failed. Please contact support.");

            if (!string.Equals(info.BundleId, _iapSettings.BundleId, StringComparison.OrdinalIgnoreCase))
                return BadRequest<PaymentResultDto>("Transaction bundle ID mismatch.");

            if (!string.Equals(info.ProductId, claims.ProductId, StringComparison.OrdinalIgnoreCase))
                return BadRequest<PaymentResultDto>("Transaction product ID mismatch.");

            if (!string.IsNullOrEmpty(info.ApplicationUsername) &&
                !string.Equals(info.ApplicationUsername, dto.TransactionToken, StringComparison.Ordinal))
            {
                return BadRequest<PaymentResultDto>("Transaction token mismatch in Apple receipt.");
            }

            if (info.PurchaseDateMs > 0)
            {
                var purchaseDate = DateTimeOffset.FromUnixTimeMilliseconds(info.PurchaseDateMs);
                if (DateTime.UtcNow - purchaseDate.UtcDateTime > TimeSpan.FromHours(24))
                    return BadRequest<PaymentResultDto>("Transaction is too old. Please contact support.");
            }
        }

        // ── 5. Create a succeeded Payment record ───────────────────────────
        var payment = new Payment
        {
            PayerUserId = request.UserId,
            Currency = _paymentSettings.DefaultCurrency,
            PaymentProvider = AppleIapSettings.ProviderName,
            ProviderTransactionId = dto.TransactionId,
            Subtotal = claims.AmountSar,
            VatAmount = 0,
            DiscountAmount = 0,
            TotalAmount = claims.AmountSar,
            Status = PaymentStatus.Succeeded,
        };

        payment.PaymentItems.Add(new PaymentItem
        {
            ItemType = targetLoad.PaymentItemType,
            ReferenceId = targetLoad.ReferenceId,
            Description = targetLoad.Description,
            Amount = claims.AmountSar,
        });

        try
        {
            await _paymentRepo.AddAsync(payment);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            // Lost a race with a concurrent request for the same Apple transactionId.
            // Replay the ConfirmAsync pipeline against the row that won.
            var winner = await _paymentRepo.GetByProviderTransactionIdAsync(dto.TransactionId, cancellationToken);
            if (winner == null)
                return BadRequest<PaymentResultDto>("Duplicate transaction, but no record found.");

            var replay = await _confirmationService.ConfirmAsync(winner.Id, cancellationToken);
            return replay.Succeeded
                ? Success(entity: replay.Result!)
                : BadRequest<PaymentResultDto>(replay.ErrorMessage ?? "Payment confirmation failed.");
        }

        // ── 6. Activate the target ─────────────────────────────────────────
        var outcome = await _confirmationService.ConfirmAsync(payment.Id, cancellationToken);
        if (!outcome.Succeeded)
        {
            if (outcome.ErrorCode is "SCHEDULE_CONFLICT_RELEASED" or "SCHEDULE_CONFLICT_REFUNDED")
                return BadRequest<PaymentResultDto>(outcome.ErrorCode);
            return BadRequest<PaymentResultDto>(outcome.ErrorMessage ?? "Payment confirmation failed.");
        }

        // ── 7. Credit tier-vs-quote overpay to the student wallet ──────────
        // Apple charges the tier price; the quote may be lower. Make the student whole.
        var tierAmount = TryGetTierAmount(claims.ProductId);
        if (tierAmount.HasValue && tierAmount.Value > claims.AmountSar)
        {
            var delta = tierAmount.Value - claims.AmountSar;
            await _walletService.CreditAsync(new WalletEntryRequest
            {
                UserId = request.UserId,
                Amount = delta,
                Type = WalletTransactionType.TopUp,
                PaymentId = payment.Id,
                ReasonCode = "IAP_TIER_OVERPAY",
                Description = $"Apple IAP tier {tierAmount.Value} SAR - quote {claims.AmountSar.ToString("F2", CultureInfo.InvariantCulture)} SAR",
            }, cancellationToken);
        }

        return Success(entity: outcome.Result!);
    }

    private static decimal? TryGetTierAmount(string productId)
    {
        var idx = productId.LastIndexOf('_');
        if (idx < 0 || idx == productId.Length - 1) return null;
        return int.TryParse(productId[(idx + 1)..], NumberStyles.Integer, CultureInfo.InvariantCulture, out var n)
            ? n
            : null;
    }

    private async Task<TargetLoadResult> LoadTargetAsync(
        IapTokenClaims claims, int userId, CancellationToken ct)
    {
        switch (claims.Kind)
        {
            case IapTargetKind.Course:
                {
                    var participant = await _participantRepo.GetByIdForPaymentAsync(claims.TargetId, ct);
                    if (participant == null)
                        return TargetLoadResult.Fail(NotFound<PaymentResultDto>("Enrollment participant not found."));

                    var enrollment = participant.Enrollment;
                    if (enrollment.PackageSubscriptionId.HasValue)
                        return TargetLoadResult.Fail(BadRequest<PaymentResultDto>("Course is part of a package — use package target."));

                    if (enrollment.OwnerUserId != userId && enrollment.PaidByUserId != userId)
                        return TargetLoadResult.Fail(BadRequest<PaymentResultDto>("Only the enrollment payer can confirm."));

                    var isSessionRequest = enrollment.Source == EnrollmentSource.SessionRequest || enrollment.CourseId == null;
                    var description = isSessionRequest
                        ? (enrollment.OpenSessionRequest?.Subject?.NameEn
                           ?? enrollment.OpenSessionRequest?.Subject?.NameAr
                           ?? "Session request enrollment")
                        : enrollment.Course?.Title ?? "Course enrollment";

                    return TargetLoadResult.Ok(PaymentItemType.CourseEnrollment, enrollment.Id, description);
                }

            case IapTargetKind.Package:
                {
                    try
                    {
                        // Verifies subscription is pending-payment and owned by this user.
                        _ = await _packageSubscriptions.GetPendingFinalPriceSarAsync(claims.TargetId, userId, ct);
                    }
                    catch (PackageException ex)
                    {
                        return TargetLoadResult.Fail(ex.Message switch
                        {
                            "PackageSubscriptionNotFound" => NotFound<PaymentResultDto>("Package subscription not found."),
                            "PackageNotPayable" => BadRequest<PaymentResultDto>("Package subscription is not pending payment."),
                            _ => BadRequest<PaymentResultDto>(ex.Message),
                        });
                    }

                    return TargetLoadResult.Ok(PaymentItemType.PackageSubscription, claims.TargetId, "Qalam package subscription");
                }

            case IapTargetKind.WalletTopUp:
                {
                    var wallet = await _walletService.GetOrCreateAsync(userId, ct);
                    if (wallet.Id != claims.TargetId)
                        return TargetLoadResult.Fail(BadRequest<PaymentResultDto>("Wallet id mismatch in token."));

                    return TargetLoadResult.Ok(PaymentItemType.WalletTopUp, wallet.Id, "Qalam wallet top-up");
                }

            default:
                return TargetLoadResult.Fail(BadRequest<PaymentResultDto>("Unknown IAP target kind."));
        }
    }

    private static bool IsUniqueViolation(DbUpdateException ex)
    {
        // SQL Server raises 2601 (unique index) or 2627 (unique constraint) on duplicate inserts.
        var inner = ex.InnerException;
        while (inner != null)
        {
            if (inner.GetType().Name == "SqlException")
            {
                var numberProp = inner.GetType().GetProperty("Number");
                if (numberProp?.GetValue(inner) is int number && (number == 2601 || number == 2627))
                    return true;
            }
            inner = inner.InnerException;
        }
        return false;
    }

    private sealed class TargetLoadResult
    {
        public bool Succeeded { get; private init; }
        public PaymentItemType PaymentItemType { get; private init; }
        public int ReferenceId { get; private init; }
        public string? Description { get; private init; }
        public Response<PaymentResultDto>? Error { get; private init; }

        public static TargetLoadResult Ok(PaymentItemType type, int referenceId, string? description) => new()
        {
            Succeeded = true,
            PaymentItemType = type,
            ReferenceId = referenceId,
            Description = description,
        };

        public static TargetLoadResult Fail(Response<PaymentResultDto> error) => new()
        {
            Succeeded = false,
            Error = error,
        };
    }
}
