using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Qalam.Data.DTOs.Payment;
using Qalam.Data.Entity.Common.Enums;
using Qalam.Data.Helpers;
using Qalam.Service.Abstracts;
using Qalam.Service.Security.Apple;

namespace Qalam.Service.Implementations;

/// <summary>
/// Wraps Apple IAP as an <see cref="IPaymentGateway"/> so the webhook pipeline,
/// gateway resolver, and reconciliation code paths can address it uniformly.
/// </summary>
/// <remarks>
/// <see cref="CreateCheckoutAsync"/> / refund / capture / void throw because IAP checkout
/// runs on-device (StoreKit) and refunds are issued by Apple. The two useful entry points
/// are <see cref="FetchAsync"/> (used by restore-purchases and reconciliation) and
/// <see cref="VerifyAndParseWebhook"/> (App Store Server Notifications V2).
/// </remarks>
public sealed class AppleIapPaymentGateway : IPaymentGateway
{
    public const string Name = AppleIapSettings.ProviderName;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private readonly AppleIapSettings _settings;
    private readonly IAppleIapService _iap;
    private readonly IAppleJwsVerifier _jws;
    private readonly ILogger<AppleIapPaymentGateway> _logger;

    public AppleIapPaymentGateway(
        IOptions<AppleIapSettings> settings,
        IAppleIapService iap,
        IAppleJwsVerifier jws,
        ILogger<AppleIapPaymentGateway> logger)
    {
        _settings = settings.Value;
        _iap = iap;
        _jws = jws;
        _logger = logger;
    }

    public string ProviderName => Name;

    public bool IsConfigured => _settings.Enabled && !string.IsNullOrWhiteSpace(_settings.PrivateKeyPem);

    public PaymentClientMode ClientMode => PaymentClientMode.NativeSdk;

    public Task<GatewayCheckoutDto> CreateCheckoutAsync(
        GatewayCheckoutRequest request,
        CancellationToken cancellationToken = default)
        => throw new NotSupportedException(
            "Apple IAP checkout runs on-device via StoreKit; call POST /Api/V1/Student/Payments/IapIntent instead.");

    public async Task<GatewayPaymentDto?> FetchAsync(
        string providerPaymentId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(providerPaymentId))
            return null;

        var info = await _iap.VerifyTransactionAsync(providerPaymentId, cancellationToken);
        if (info == null)
            return null;

        return new GatewayPaymentDto
        {
            Id = info.TransactionId,
            Status = string.IsNullOrEmpty(info.Environment) ? "verified" : info.Environment.ToLowerInvariant(),
            MappedStatus = PaymentStatus.Succeeded,
            AmountHalalas = 0,
            Currency = "SAR",
            FeeHalalas = null,
            CreatedAt = info.PurchaseDateMs > 0
                ? DateTimeOffset.FromUnixTimeMilliseconds(info.PurchaseDateMs).UtcDateTime
                : null,
        };
    }

    public Task<GatewayRefundDto> RefundAsync(
        string providerPaymentId,
        int? amountHalalas = null,
        CancellationToken cancellationToken = default)
        => throw new NotSupportedException(
            "Apple IAP refunds are issued by Apple Support, not the merchant. React to App Store Server Notifications V2.");

    public Task<GatewayPaymentDto?> CaptureAsync(
        string providerPaymentId,
        int? amountHalalas = null,
        CancellationToken cancellationToken = default)
        => throw new NotSupportedException("Apple IAP captures automatically at purchase.");

    public Task<GatewayPaymentDto?> VoidAsync(
        string providerPaymentId,
        CancellationToken cancellationToken = default)
        => throw new NotSupportedException("Apple IAP cannot be voided from the merchant side.");

    public PaymentWebhookParseResult VerifyAndParseWebhook(
        string rawBody,
        IReadOnlyDictionary<string, string> headers)
    {
        if (!_settings.WebhookEnabled)
        {
            _logger.LogInformation("Apple IAP webhook disabled by settings; ignoring delivery");
            return PaymentWebhookParseResult.NotConfigured();
        }

        if (string.IsNullOrWhiteSpace(rawBody))
            return PaymentWebhookParseResult.Ignored("empty");

        // Envelope: { "signedPayload": "<JWS>" }
        string signedPayload;
        try
        {
            using var doc = JsonDocument.Parse(rawBody);
            if (!doc.RootElement.TryGetProperty("signedPayload", out var sp) || sp.ValueKind != JsonValueKind.String)
                return PaymentWebhookParseResult.Ignored("no_signedPayload");
            signedPayload = sp.GetString() ?? string.Empty;
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Apple IAP webhook body is not valid JSON");
            return PaymentWebhookParseResult.Ignored("invalid_json");
        }

        var payload = _jws.Verify<AppleNotificationPayloadDto>(signedPayload);
        if (payload == null)
            return PaymentWebhookParseResult.Unauthorized();

        // Bundle guard: refuse notifications for another app or environment we didn't opt into.
        if (payload.Data != null
            && !string.IsNullOrEmpty(payload.Data.BundleId)
            && !string.Equals(payload.Data.BundleId, _settings.BundleId, StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogWarning("Apple IAP webhook bundleId mismatch: {Actual} vs expected {Expected}",
                payload.Data.BundleId, _settings.BundleId);
            return PaymentWebhookParseResult.Unauthorized();
        }

        if (_settings.UseSandbox
            && payload.Data != null
            && !string.IsNullOrEmpty(payload.Data.Environment)
            && !payload.Data.Environment.Equals("Sandbox", StringComparison.OrdinalIgnoreCase))
        {
            // Opt-in sandbox endpoints should not receive production events.
            _logger.LogWarning("Apple IAP sandbox webhook received a non-sandbox event: {Env}", payload.Data.Environment);
            return PaymentWebhookParseResult.Ignored("wrong_env");
        }

        var notificationType = (payload.NotificationType ?? string.Empty).Trim().ToUpperInvariant();
        var subtype = (payload.Subtype ?? string.Empty).Trim().ToUpperInvariant();
        var notificationUuid = payload.NotificationUuid ?? Guid.NewGuid().ToString("N");

        // TEST and unverifiable types still dedupe via notificationUuid.
        if (notificationType == "TEST")
            return PaymentWebhookParseResult.Success(
                providerPaymentId: "test",
                eventType: "apple_test",
                mappedStatus: null,
                providerEventId: notificationUuid,
                message: "test");

        // Transaction payload (optional for TEST, required for everything else).
        AppleTransactionPayloadDto? tx = null;
        if (!string.IsNullOrWhiteSpace(payload.Data?.SignedTransactionInfo))
        {
            tx = _jws.Verify<AppleTransactionPayloadDto>(payload.Data!.SignedTransactionInfo!);
            if (tx == null)
            {
                _logger.LogWarning("Apple IAP webhook signedTransactionInfo failed verification");
                return PaymentWebhookParseResult.Unauthorized();
            }
        }

        var transactionId = tx?.TransactionId;
        if (string.IsNullOrWhiteSpace(transactionId))
        {
            _logger.LogInformation("Apple IAP webhook has no transactionId; type={Type}", notificationType);
            return PaymentWebhookParseResult.Success(
                providerPaymentId: notificationUuid,
                eventType: $"apple_{notificationType.ToLowerInvariant()}",
                mappedStatus: null,
                providerEventId: notificationUuid,
                message: "no_transaction");
        }

        return notificationType switch
        {
            "REFUND" => PaymentWebhookParseResult.Success(
                providerPaymentId: transactionId,
                eventType: "apple_refund",
                mappedStatus: PaymentStatus.Refunded,
                providerEventId: notificationUuid,
                message: subtype),

            "REVOKE" => PaymentWebhookParseResult.Success(
                providerPaymentId: transactionId,
                eventType: "apple_revoke",
                mappedStatus: PaymentStatus.Refunded,
                providerEventId: notificationUuid,
                message: subtype),

            "REFUND_DECLINED" => PaymentWebhookParseResult.Success(
                providerPaymentId: transactionId,
                eventType: "apple_refund_declined",
                mappedStatus: null,
                providerEventId: notificationUuid,
                message: subtype),

            "CONSUMPTION_REQUEST" => PaymentWebhookParseResult.Success(
                providerPaymentId: transactionId,
                eventType: "apple_consumption_request",
                mappedStatus: null,
                providerEventId: notificationUuid,
                message: "deferred"),

            _ => PaymentWebhookParseResult.Success(
                providerPaymentId: transactionId,
                eventType: $"apple_{notificationType.ToLowerInvariant()}",
                mappedStatus: null,
                providerEventId: notificationUuid,
                message: subtype),
        };
    }

    /// <summary>App Store Server Notifications V2 outer payload (after JWS verification).</summary>
    public sealed class AppleNotificationPayloadDto
    {
        public string? NotificationType { get; set; }
        public string? Subtype { get; set; }
        public string? NotificationUuid { get; set; }
        public AppleNotificationDataDto? Data { get; set; }
    }

    public sealed class AppleNotificationDataDto
    {
        public string? BundleId { get; set; }
        public string? Environment { get; set; }
        public string? SignedTransactionInfo { get; set; }
        public string? SignedRenewalInfo { get; set; }
    }

    /// <summary>Signed transaction payload (inside <c>data.signedTransactionInfo</c>).</summary>
    public sealed class AppleTransactionPayloadDto
    {
        public string? TransactionId { get; set; }
        public string? OriginalTransactionId { get; set; }
        public string? BundleId { get; set; }
        public string? ProductId { get; set; }
        public string? Environment { get; set; }
        public long PurchaseDate { get; set; }
        public long RevocationDate { get; set; }
        public int RevocationReason { get; set; }
    }
}
