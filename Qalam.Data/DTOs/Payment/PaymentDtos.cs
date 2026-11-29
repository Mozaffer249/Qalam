using Qalam.Data.Entity.Common.Enums;

namespace Qalam.Data.DTOs.Payment;

/// <summary>
/// Body for paying an enrollment. Single payer (request owner) pays full AmountDue;
/// [ParticipantId] may be any participant on that enrollment.
/// </summary>
public class PayEnrollmentParticipantRequestDto
{
    /// <summary>
    /// Primary key of <c>EnrollmentParticipant</c> — found on request detail
    /// <c>payParticipantId</c> or GET Student/Enrollments.
    /// </summary>
    public int ParticipantId { get; set; }
}

/// <summary>
/// Result of a successful payment confirmation.
/// </summary>
public class PaymentResultDto
{
    public int? PackageSubscriptionId { get; set; }
    public int PaymentId { get; set; }
    public PaymentStatus Status { get; set; }
    public decimal TotalAmount { get; set; }
    public string Currency { get; set; } = "SAR";
    public DateTime PaidAt { get; set; }

    /// <summary>True when the parent enrollment is now Active (single full payment).</summary>
    public bool EnrollmentActivated { get; set; }

    /// <summary>Number of CourseSchedule rows generated as part of this payment (0 unless activation happened).</summary>
    public int SchedulesCreated { get; set; }
}

/// <summary>Body for creating a Moyasar payment intent.</summary>
public class CreatePaymentIntentRequestDto
{
    public int ParticipantId { get; set; }

    /// <summary>
    /// Optional student-app return URL for same-tab web checkout
    /// (e.g. https://student-staging.qalam.net.sa/payments/return).
    /// Origin must be listed in Cors:AllowedOrigins.
    /// </summary>
    public string? AppReturnUrl { get; set; }
}

/// <summary>Client checkout payload — amount is fixed by the backend via givenId.</summary>
public class PaymentIntentDto
{
    public int PaymentId { get; set; }
    public string Provider { get; set; } = string.Empty;
    public PaymentClientMode ClientMode { get; set; }
    public string GivenId { get; set; } = string.Empty;
    public int AmountHalalas { get; set; }
    public string Currency { get; set; } = "SAR";
    public string? PublishableApiKey { get; set; }
    public string? RedirectUrl { get; set; }
    public string? ClientSecret { get; set; }
    public string? CallbackUrl { get; set; }
    public string? ApplePayMerchantId { get; set; }
    public string? ApplePayLabel { get; set; }
    public string Description { get; set; } = string.Empty;
    public Dictionary<string, string> Metadata { get; set; } = new();
}

/// <summary>What the Apple IAP purchase is paying for.</summary>
public enum IapTargetKind
{
    Course = 1,
    Package = 2,
    WalletTopUp = 3
}

/// <summary>Discriminated target of an Apple IAP intent.</summary>
public class IapIntentTargetDto
{
    public IapTargetKind Kind { get; set; }

    /// <summary>EnrollmentParticipant.Id for <see cref="IapTargetKind.Course"/>.</summary>
    public int? ParticipantId { get; set; }

    /// <summary>PackageSubscription.Id for <see cref="IapTargetKind.Package"/>.</summary>
    public int? PackageSubscriptionId { get; set; }

    /// <summary>Amount in SAR for <see cref="IapTargetKind.WalletTopUp"/>.</summary>
    public decimal? AmountSar { get; set; }
}

/// <summary>Request body for creating an Apple IAP intent.</summary>
public class CreateIapIntentRequestDto
{
    public IapIntentTargetDto Target { get; set; } = new();
}

/// <summary>Response from the IAP intent endpoint — passed to StoreKit on the client.</summary>
public class IapIntentResponseDto
{
    /// <summary>App Store product ID (e.g. "com.qalam.sa.session.tier_50").</summary>
    public string IapProductId { get; set; } = string.Empty;

    /// <summary>Signed JWT that links this intent back to the enrollment participant.</summary>
    public string TransactionToken { get; set; } = string.Empty;

    /// <summary>Amount in SAR (informational — Apple charges the tier price).</summary>
    public double AmountSar { get; set; }
}

/// <summary>Request body for confirming an Apple IAP after StoreKit reports a successful purchase.</summary>
/// <remarks>
/// The target (course/package/walletTopUp) and the authorized user/amount are encoded in
/// <see cref="TransactionToken"/>. The server rebuilds the target from the token's claims.
/// </remarks>
public class ConfirmIapPaymentRequestDto
{
    /// <summary>Apple transaction ID returned by StoreKit (purchaseID).</summary>
    public string TransactionId { get; set; } = string.Empty;

    /// <summary>The token returned by IapIntent — carries kind + targetId + userId + amount.</summary>
    public string TransactionToken { get; set; } = string.Empty;
}

/// <summary>Paginated student payment history row.</summary>
public class StudentPaymentListItemDto
{
    public int? PackageSubscriptionId { get; set; }
    public int PaymentId { get; set; }
    public PaymentStatus Status { get; set; }
    public decimal TotalAmount { get; set; }
    public string Currency { get; set; } = "SAR";
    public DateTime? PaidAt { get; set; }
    public string Description { get; set; } = string.Empty;
    public int? EnrollmentId { get; set; }
    public string Provider { get; set; } = string.Empty;
    public decimal RefundedAmount { get; set; }
}

public class PaymentReceiptItemDto
{
    public string ItemType { get; set; } = string.Empty;
    public int ReferenceId { get; set; }
    public string? Description { get; set; }
    public decimal Amount { get; set; }
}

public class PaymentReceiptRefundDto
{
    public int RefundId { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "SAR";
    public string Status { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}

/// <summary>Student-facing payment receipt detail.</summary>
public class StudentPaymentReceiptDto
{
    public int? PackageSubscriptionId { get; set; }
    public int PaymentId { get; set; }
    public PaymentStatus Status { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal Subtotal { get; set; }
    public decimal VatAmount { get; set; }
    public decimal DiscountAmount { get; set; }
    public string Currency { get; set; } = "SAR";
    public DateTime? PaidAt { get; set; }
    public string Description { get; set; } = string.Empty;
    public int? EnrollmentId { get; set; }
    public string Provider { get; set; } = string.Empty;
    public string? ProviderTransactionId { get; set; }
    public string? InvoiceNumber { get; set; }
    public decimal RefundedAmount { get; set; }
    public string? CourseTitle { get; set; }
    public string? TeacherName { get; set; }
    public List<PaymentReceiptItemDto> Items { get; set; } = new();
    public List<PaymentReceiptRefundDto> Refunds { get; set; } = new();
}

/// <summary>Body for confirming a Moyasar payment after 3DS / SDK result.</summary>
public class ConfirmPaymentRequestDto
{
    public string GivenId { get; set; } = string.Empty;
}

/// <summary>Client payload for Apple IAP — product ID to purchase + server token.</summary>
public class IapIntentDto
{
    public string IapProductId { get; set; } = string.Empty;
    public string TransactionToken { get; set; } = string.Empty;
    public decimal AmountSar { get; set; }
}

/// <summary>One transaction the client wants restored.</summary>
public class RestoreIapTransactionDto
{
    public string TransactionId { get; set; } = string.Empty;

    /// <summary>
    /// The server-minted intent token the client passed to StoreKit as applicationUsername.
    /// Required to recover a purchase that was never confirmed; omit for already-confirmed restores.
    /// </summary>
    public string? TransactionToken { get; set; }
}

public class RestoreIapPurchasesRequestDto
{
    public List<RestoreIapTransactionDto> Items { get; set; } = new();
}

public enum RestoreIapStatus
{
    AlreadyApplied = 1,
    Recovered = 2,
    Refunded = 3,
    Rejected = 4,
    Unknown = 5
}

public class RestoreIapItemResultDto
{
    public string TransactionId { get; set; } = string.Empty;
    public RestoreIapStatus Status { get; set; }
    public string? Message { get; set; }
    public IapTargetKind? AppliedKind { get; set; }
    public int? AppliedTargetId { get; set; }
}

public class RestoreIapSummaryDto
{
    public decimal WalletBalanceSar { get; set; }
    public int ActiveEnrollmentCount { get; set; }
    public int ActivePackageCount { get; set; }
}

public class RestoreIapPurchasesResultDto
{
    public List<RestoreIapItemResultDto> Results { get; set; } = new();
    public RestoreIapSummaryDto Summary { get; set; } = new();
}

public class EnrollmentParticipantPaymentSummaryDto
{
    public int ParticipantId { get; set; }
    public int StudentId { get; set; }
    public string? StudentName { get; set; }
    public PaymentStatus PaymentStatus { get; set; }
    public DateTime? PaidAt { get; set; }
    public decimal Share { get; set; }
}

/// <summary>
/// Unified payment summary. Individual: one participant; Group: one per member.
/// </summary>
public class EnrollmentPaymentSummaryDto
{
    public int EnrollmentId { get; set; }
    public EnrollmentKind Kind { get; set; }
    public EnrollmentStatus EnrollmentStatus { get; set; }
    public DateTime? PaymentDeadline { get; set; }
    public DateTime? ActivatedAt { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal AmountPaid { get; set; }
    public decimal AmountRemaining { get; set; }
    public string Currency { get; set; } = "SAR";
    public List<EnrollmentParticipantPaymentSummaryDto> Participants { get; set; } = new();
}
