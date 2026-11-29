using Microsoft.EntityFrameworkCore;
using Qalam.Data.Entity.Packages;
using Qalam.Infrastructure.context;
using Qalam.Infrastructure.Repositories;
using Qalam.Service.Packages;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Qalam.Data.DTOs.Payment;
using Qalam.Data.DTOs.Platform;
using Qalam.Data.Entity.Common.Enums;
using Qalam.Data.Entity.Payment;
using Qalam.Data.Helpers;
using Qalam.Infrastructure.Abstracts;
using Qalam.Service.Abstracts;
using Qalam.Service.Payments;

namespace Qalam.Service.Implementations;

public class PaymentIntentService : IPaymentIntentService
{
    private readonly IEnrollmentParticipantRepository _participantRepository;
    private readonly IPaymentRepository _paymentRepository;
    private readonly IStudentCoursePriceResolver _coursePriceResolver;
    private readonly IPaymentGatewayResolver _gatewayResolver;
    private readonly IPaymentGatewaySettingsProvider _gatewaySettings;
    private readonly IPaymentTransactionEventService _events;
    private readonly PaymentSettings _settings;
    private readonly IConfiguration _configuration;
    private readonly ILogger<PaymentIntentService> _logger;
    private readonly ApplicationDBContext? _db;
    private readonly PackageSubscriptionService? _packages;

    public PaymentIntentService(
        IEnrollmentParticipantRepository participantRepository,
        IPaymentRepository paymentRepository,
        IStudentCoursePriceResolver coursePriceResolver,
        IPaymentGatewayResolver gatewayResolver,
        IPaymentGatewaySettingsProvider gatewaySettings,
        IPaymentTransactionEventService events,
        IOptions<PaymentSettings> settings,
        IConfiguration configuration,
        ILogger<PaymentIntentService> logger, ApplicationDBContext? db = null, PackageSubscriptionService? packages = null)
    {
        _participantRepository = participantRepository;
        _paymentRepository = paymentRepository;
        _coursePriceResolver = coursePriceResolver;
        _gatewayResolver = gatewayResolver;
        _gatewaySettings = gatewaySettings;
        _events = events;
        _settings = settings.Value;
        _configuration = configuration;
        _logger = logger;
        _db = db;
        _packages = packages;
    }

    public async Task<PaymentIntentServiceResult> CreateAsync(
        int participantId,
        int userId,
        string? appReturnUrl = null,
        CancellationToken cancellationToken = default)
    {
        IPaymentGateway gateway;
        try
        {
            gateway = await _gatewayResolver.ResolveActiveAsync(cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return PaymentIntentServiceResult.Fail("PROVIDER_NOT_CONFIGURED", ex.Message);
        }

        if (gateway.ProviderName.Equals(MockPaymentGateway.Name, StringComparison.OrdinalIgnoreCase))
            return PaymentIntentServiceResult.Fail(
                "USE_MOCK_PAY",
                "Active provider is Mock — use the free-trial / mock pay endpoint.");

        var participant = await _participantRepository.GetByIdForPaymentAsync(participantId, cancellationToken);
        if (participant == null)
            return PaymentIntentServiceResult.Fail("NOT_FOUND", "Enrollment participant not found.");

        var enrollment = participant.Enrollment;
        if (enrollment.PackageSubscriptionId.HasValue)
            return PaymentIntentServiceResult.Fail("PackageNotPayable", "Use the package checkout.");

        if (enrollment.EnrollmentStatus != EnrollmentStatus.PendingPayment)
            return PaymentIntentServiceResult.Fail("INVALID_STATUS", "Only pending-payment enrollments can be paid.");

        var now = DateTime.UtcNow;
        if (enrollment.PaymentDeadline.HasValue && enrollment.PaymentDeadline.Value < now)
            return PaymentIntentServiceResult.Fail("DEADLINE_EXPIRED", "Payment deadline has expired.");

        if (enrollment.EnrollmentRequest == null
            && (enrollment.SelectedSessionSlots == null || enrollment.SelectedSessionSlots.Count == 0))
        {
            return PaymentIntentServiceResult.Fail(
                "MISSING_SCHEDULE",
                "Enrollment is missing schedule selections — cannot generate schedules.");
        }

        var ownerUserId = enrollment.EnrollmentRequest?.RequestedByUserId ?? enrollment.OwnerUserId;
        if (!ownerUserId.HasValue || ownerUserId.Value != userId)
            return PaymentIntentServiceResult.Fail("NOT_OWNER", "Only the enrollment owner can pay for this enrollment.");

        if (enrollment.PaidByUserId.HasValue
            || enrollment.Participants.Any(p => p.PaymentStatus == PaymentStatus.Succeeded))
            return PaymentIntentServiceResult.Fail("ALREADY_PAID", "This enrollment has already been paid.");

        var totalAmount = _coursePriceResolver.ResolveEnrollmentPayableAmount(enrollment);
        if (totalAmount <= 0)
            return PaymentIntentServiceResult.Fail(
                "ZERO_AMOUNT",
                "Use the free-trial pay endpoint for zero-amount enrollments.");

        var isSessionRequest = enrollment.Source == EnrollmentSource.SessionRequest
            || enrollment.CourseId == null;

        var description = isSessionRequest
            ? (enrollment.OpenSessionRequest?.Subject?.NameEn
               ?? enrollment.OpenSessionRequest?.Subject?.NameAr
               ?? "Session request enrollment")
            : enrollment.Course?.Title ?? $"Enrollment #{enrollment.Id}";

        // Admin-controlled Moyasar mode (DB) with env fallback; other gateways use their fixed ClientMode.
        var effectiveMode = await ResolveEffectiveClientModeAsync(gateway, cancellationToken);

        Payment payment;
        string givenId;
        var reuseNative = effectiveMode == PaymentClientMode.NativeSdk
            ? await _paymentRepository.GetOpenIntentForEnrollmentAsync(
                enrollment.Id,
                gateway.ProviderName,
                cancellationToken)
            : null;

        if (reuseNative != null)
        {
            payment = reuseNative;
            givenId = string.IsNullOrWhiteSpace(payment.ProviderTransactionId)
                ? Guid.NewGuid().ToString()
                : payment.ProviderTransactionId!;

            if (payment.TotalAmount != totalAmount
                || payment.Subtotal != totalAmount
                || payment.Currency != _settings.DefaultCurrency
                || payment.PayerUserId != userId
                || string.IsNullOrWhiteSpace(payment.ProviderTransactionId))
            {
                payment.PayerUserId = userId;
                payment.Currency = _settings.DefaultCurrency;
                payment.ProviderTransactionId = givenId;
                payment.Subtotal = totalAmount;
                payment.VatAmount = 0;
                payment.DiscountAmount = 0;
                payment.TotalAmount = totalAmount;
                payment.UpdatedAt = now;
                foreach (var item in payment.PaymentItems.Where(i =>
                             i.ItemType == PaymentItemType.CourseEnrollment
                             && i.ReferenceId == enrollment.Id))
                {
                    item.Amount = totalAmount;
                    item.Description = description;
                }

                await _paymentRepository.UpdateAsync(payment);
            }

            await RecordIntentEventAsync(
                payment,
                enrollment.Id,
                participant.Id,
                enrollment.EnrollmentRequestId,
                enrollment.SessionRequestId,
                PaymentTransactionEventType.IntentReused,
                PaymentTransactionEventResult.Success,
                cancellationToken);
        }
        else
        {
            // Hosted: cancel prior Pending rows so finance pending sum stays accurate,
            // but keep ProviderTransactionId for late webhook matching.
            if (effectiveMode == PaymentClientMode.HostedRedirect)
            {
                await _paymentRepository.CancelOpenIntentsForEnrollmentAsync(
                    enrollment.Id,
                    gateway.ProviderName,
                    cancellationToken);
            }

            givenId = Guid.NewGuid().ToString();
            payment = new Payment
            {
                PayerUserId = userId,
                Currency = _settings.DefaultCurrency,
                PaymentProvider = gateway.ProviderName,
                ProviderTransactionId = givenId,
                Subtotal = totalAmount,
                VatAmount = 0,
                DiscountAmount = 0,
                TotalAmount = totalAmount,
                Status = PaymentStatus.Pending
            };
            payment.PaymentItems.Add(new PaymentItem
            {
                ItemType = PaymentItemType.CourseEnrollment,
                ReferenceId = enrollment.Id,
                Description = description,
                Amount = totalAmount
            });
            await _paymentRepository.AddAsync(payment);

            await RecordIntentEventAsync(
                payment,
                enrollment.Id,
                participant.Id,
                enrollment.EnrollmentRequestId,
                enrollment.SessionRequestId,
                PaymentTransactionEventType.IntentCreated,
                PaymentTransactionEventResult.Success,
                cancellationToken);
        }

        var metadata = new Dictionary<string, string>
        {
            ["enrollmentId"] = enrollment.Id.ToString(),
            ["participantId"] = participant.Id.ToString(),
            ["paymentId"] = payment.Id.ToString()
        };

        return await StartCheckoutAsync(
            gateway,
            payment,
            givenId,
            description,
            metadata,
            effectiveMode,
            appReturnUrl,
            (type, result, error, notes) => RecordIntentEventAsync(
                payment,
                enrollment.Id,
                participant.Id,
                enrollment.EnrollmentRequestId,
                enrollment.SessionRequestId,
                type,
                result,
                cancellationToken,
                error,
                notes),
            cancellationToken);
    }

    public async Task<PaymentIntentServiceResult> CreatePackageAsync(int id, int userId, string? appReturnUrl,
        CancellationToken cancellationToken = default)
    {
        var db = _db!;
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await PackageLocks.AcquireAsync(db, $"package-subscription:{id}", cancellationToken);
        var row = await _packages!.LoadAsync(id, userId, cancellationToken);
        if (PackageSubscriptionService.Status(row, DateTime.UtcNow) != PackageSubscriptionStatus.PendingPayment)
            throw new PackageException("PackageNotPayable");
        var offer = PackageSubscriptionService.ReadOffer(row);
        if (offer.Price.FinalPrice <= 0)
            throw new PackageException("PackageInvalidPaymentMethod");

        IPaymentGateway gateway;
        try
        {
            gateway = await _gatewayResolver.ResolveActiveAsync(cancellationToken);
        }
        catch (InvalidOperationException)
        {
            throw new PackageException("PackagePaymentUnavailable");
        }
        if (gateway.ProviderName == MockPaymentGateway.Name)
            throw new PackageException("PackageUseMock");

        var mode = await ResolveEffectiveClientModeAsync(gateway, cancellationToken);
        var payment = mode == PaymentClientMode.NativeSdk
            ? await db.Payments.Where(x => x.Status == PaymentStatus.Pending && x.PaymentProvider == gateway.ProviderName
                && x.PaymentItems.Any(i => i.ItemType == PaymentItemType.PackageSubscription && i.ReferenceId == id))
                .OrderByDescending(x => x.Id).FirstOrDefaultAsync(cancellationToken)
            : null;
        var reused = payment != null;
        payment ??= PackageSettlementService.CreatePayment(row, offer, gateway.ProviderName);
        if (!reused)
            await _paymentRepository.AddAsync(payment);

        Task Record(PaymentTransactionEventType type, PaymentTransactionEventResult result, string? error, string? notes)
            => _events.RecordAsync(new PaymentTransactionEventRequest
            {
                PaymentId = payment.Id, PaymentProvider = gateway.ProviderName, Source = PaymentTransactionEventSource.Intent,
                EventType = type, Result = result, StatusAfter = payment.Status, Amount = payment.TotalAmount,
                Currency = payment.Currency, ProviderPaymentId = payment.ProviderTransactionId,
                ProviderInvoiceId = payment.ProviderInvoiceId, ErrorMessage = error,
                Notes = $"package_subscription:{id} {notes}".TrimEnd()
            }, cancellationToken);
        await Record(reused ? PaymentTransactionEventType.IntentReused : PaymentTransactionEventType.IntentCreated,
            PaymentTransactionEventResult.Success, null, null);

        var result = await StartCheckoutAsync(gateway, payment, payment.ProviderTransactionId!, offer.NameEn,
            new() { ["paymentId"] = payment.Id.ToString(), ["packageSubscriptionId"] = id.ToString() },
            mode, appReturnUrl, Record, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return result;
    }

    public async Task<PaymentIntentServiceResult> CreateWalletTopUpAsync(
        int walletId,
        int userId,
        decimal amount,
        string? appReturnUrl = null,
        CancellationToken cancellationToken = default)
    {
        amount = Math.Round(amount, 2, MidpointRounding.AwayFromZero);
        if (amount < _settings.Wallet.MinTopUp || amount > _settings.Wallet.MaxTopUp)
            return PaymentIntentServiceResult.Fail(
                "WALLET_TOPUP_OUT_OF_RANGE",
                $"Top-up amount must be between {_settings.Wallet.MinTopUp} and {_settings.Wallet.MaxTopUp}.");

        IPaymentGateway gateway;
        try
        {
            gateway = await _gatewayResolver.ResolveActiveAsync(cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return PaymentIntentServiceResult.Fail("PROVIDER_NOT_CONFIGURED", ex.Message);
        }

        if (gateway.ProviderName.Equals(MockPaymentGateway.Name, StringComparison.OrdinalIgnoreCase))
            return PaymentIntentServiceResult.Fail("USE_MOCK_PAY", "Active provider is Mock.");

        const string description = "Qalam wallet top-up";
        var effectiveMode = await ResolveEffectiveClientModeAsync(gateway, cancellationToken);
        var givenId = Guid.NewGuid().ToString();
        var payment = new Payment
        {
            PayerUserId = userId,
            Currency = _settings.DefaultCurrency,
            PaymentProvider = gateway.ProviderName,
            ProviderTransactionId = givenId,
            Subtotal = amount,
            VatAmount = 0,
            DiscountAmount = 0,
            TotalAmount = amount,
            Status = PaymentStatus.Pending
        };
        payment.PaymentItems.Add(new PaymentItem
        {
            ItemType = PaymentItemType.WalletTopUp,
            ReferenceId = walletId,
            Description = description,
            Amount = amount
        });
        await _paymentRepository.AddAsync(payment);

        Task Record(PaymentTransactionEventType type, PaymentTransactionEventResult result, string? error, string? notes)
            => _events.RecordAsync(new PaymentTransactionEventRequest
            {
                PaymentId = payment.Id,
                PaymentProvider = payment.PaymentProvider,
                Source = PaymentTransactionEventSource.Intent,
                EventType = type,
                Result = result,
                StatusAfter = payment.Status,
                Amount = payment.TotalAmount,
                Currency = payment.Currency,
                ProviderPaymentId = payment.ProviderTransactionId,
                ProviderInvoiceId = payment.ProviderInvoiceId,
                ErrorMessage = error,
                Notes = notes ?? "wallet_topup"
            }, cancellationToken);

        await Record(PaymentTransactionEventType.IntentCreated, PaymentTransactionEventResult.Success, null, null);

        var metadata = new Dictionary<string, string>
        {
            ["walletId"] = walletId.ToString(),
            ["paymentId"] = payment.Id.ToString(),
            ["purpose"] = "wallet_topup"
        };

        return await StartCheckoutAsync(
            gateway, payment, givenId, description, metadata, effectiveMode, appReturnUrl, Record, cancellationToken);
    }

    private async Task<PaymentIntentServiceResult> StartCheckoutAsync(
        IPaymentGateway gateway,
        Payment payment,
        string givenId,
        string description,
        Dictionary<string, string> metadata,
        PaymentClientMode effectiveMode,
        string? appReturnUrl,
        Func<PaymentTransactionEventType, PaymentTransactionEventResult, string?, string?, Task> recordEvent,
        CancellationToken cancellationToken)
    {
        GatewayCheckoutDto checkout;
        try
        {
            var allowedOrigins = PaymentAppReturnUrlHelper.ReadAllowedOrigins(_configuration);
            var sanitizedAppReturn = PaymentAppReturnUrlHelper.Resolve(
                appReturnUrl,
                _settings.Moyasar.AppReturnUrl,
                allowedOrigins);

            string? gatewayCallback = null;
            if (!string.IsNullOrWhiteSpace(sanitizedAppReturn)
                && !string.IsNullOrWhiteSpace(_settings.Moyasar.CallbackUrl))
            {
                gatewayCallback = PaymentAppReturnUrlHelper.AppendAppQuery(
                    _settings.Moyasar.CallbackUrl,
                    sanitizedAppReturn);
            }

            checkout = await gateway.CreateCheckoutAsync(new GatewayCheckoutRequest
            {
                GivenId = givenId,
                AmountHalalas = MinorUnitConverter.ToHalalas(payment.TotalAmount),
                Currency = payment.Currency,
                Description = description,
                Metadata = metadata,
                PreferredClientMode = effectiveMode,
                CallbackUrl = gatewayCallback
            }, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "CreateCheckout failed for provider {Provider}", gateway.ProviderName);
            payment.Status = PaymentStatus.Failed;
            payment.FailureMessage = Truncate(ex.Message, 500);
            payment.UpdatedAt = DateTime.UtcNow;
            await _paymentRepository.UpdateAsync(payment);
            await recordEvent(
                PaymentTransactionEventType.CheckoutFailed,
                PaymentTransactionEventResult.Failed,
                Truncate(ex.Message, 1000),
                null);
            return PaymentIntentServiceResult.Fail("CHECKOUT_FAILED", ex.Message);
        }

        // Hosted providers return their own transaction ref (tran_ref / checkout id / invoice id).
        if (!string.IsNullOrWhiteSpace(checkout.ProviderPaymentRef)
            && !checkout.ProviderPaymentRef.Equals(givenId, StringComparison.Ordinal))
        {
            payment.ProviderTransactionId = checkout.ProviderPaymentRef;
            // Moyasar HostedRedirect: ProviderPaymentRef is the invoice id — retain it permanently.
            if (checkout.ClientMode == PaymentClientMode.HostedRedirect
                && gateway.ProviderName.Equals(MoyasarPaymentGateway.Name, StringComparison.OrdinalIgnoreCase))
            {
                payment.ProviderInvoiceId = checkout.ProviderPaymentRef;
            }

            payment.UpdatedAt = DateTime.UtcNow;
            await _paymentRepository.UpdateAsync(payment);
        }

        await recordEvent(
            PaymentTransactionEventType.CheckoutCreated,
            PaymentTransactionEventResult.Success,
            null,
            checkout.ClientMode.ToString());

        return PaymentIntentServiceResult.Ok(new PaymentIntentDto
        {
            PaymentId = payment.Id,
            Provider = gateway.ProviderName,
            ClientMode = checkout.ClientMode,
            GivenId = payment.ProviderTransactionId ?? givenId,
            AmountHalalas = MinorUnitConverter.ToHalalas(payment.TotalAmount),
            Currency = payment.Currency,
            PublishableApiKey = checkout.PublishableKey,
            RedirectUrl = checkout.RedirectUrl,
            ClientSecret = checkout.ClientSecret,
            CallbackUrl = checkout.CallbackUrl,
            ApplePayMerchantId = checkout.ApplePayMerchantId,
            ApplePayLabel = checkout.ApplePayLabel,
            Description = description,
            Metadata = metadata
        });
    }

    private async Task RecordIntentEventAsync(
        Payment payment,
        int enrollmentId,
        int participantId,
        int? enrollmentRequestId,
        int? openSessionRequestId,
        PaymentTransactionEventType eventType,
        PaymentTransactionEventResult result,
        CancellationToken cancellationToken,
        string? error = null,
        string? notes = null)
    {
        await _events.RecordAsync(new PaymentTransactionEventRequest
        {
            PaymentId = payment.Id,
            EnrollmentId = enrollmentId,
            EnrollmentParticipantId = participantId,
            EnrollmentRequestId = enrollmentRequestId,
            OpenSessionRequestId = openSessionRequestId,
            PaymentProvider = payment.PaymentProvider,
            Source = PaymentTransactionEventSource.Intent,
            EventType = eventType,
            Result = result,
            StatusBefore = null,
            StatusAfter = payment.Status,
            Amount = payment.TotalAmount,
            Currency = payment.Currency,
            ProviderPaymentId = payment.ProviderTransactionId,
            ProviderInvoiceId = payment.ProviderInvoiceId,
            ErrorMessage = error,
            Notes = notes
        }, cancellationToken);
    }

    private async Task<PaymentClientMode> ResolveEffectiveClientModeAsync(
        IPaymentGateway gateway,
        CancellationToken cancellationToken)
    {
        if (!gateway.ProviderName.Equals(MoyasarPaymentGateway.Name, StringComparison.OrdinalIgnoreCase))
            return gateway.ClientMode;

        var settings = await _gatewaySettings.GetSettingsAsync(cancellationToken);
        var raw = string.IsNullOrWhiteSpace(settings.MoyasarClientMode)
            ? _settings.Moyasar.ClientMode
            : settings.MoyasarClientMode;
        return PaymentGatewaySettingsDefaults.ToClientMode(raw);
    }

    private static string? Truncate(string? s, int max)
        => string.IsNullOrEmpty(s) ? s : (s.Length <= max ? s : s[..max]);
}
