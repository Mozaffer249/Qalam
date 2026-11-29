using MediatR;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using Qalam.Core.Bases;
using Qalam.Core.Resources.Shared;
using Qalam.Data.DTOs.Payment;
using Qalam.Data.Helpers;
using Qalam.Infrastructure.Abstracts;
using Qalam.Service.Abstracts;
using Qalam.Service.Packages;

namespace Qalam.Core.Features.Student.Payments.Commands.CreateIapIntent;

public class CreateIapIntentCommandHandler : ResponseHandler,
    IRequestHandler<CreateIapIntentCommand, Response<IapIntentResponseDto>>
{
    private readonly IEnrollmentParticipantRepository _participantRepo;
    private readonly IStudentCoursePriceResolver _priceResolver;
    private readonly IAppleIapService _iap;
    private readonly PackageSubscriptionService _packageSubscriptions;
    private readonly IStudentWalletService _walletService;
    private readonly PaymentSettings _paymentSettings;

    public CreateIapIntentCommandHandler(
        IEnrollmentParticipantRepository participantRepo,
        IStudentCoursePriceResolver priceResolver,
        IAppleIapService iap,
        PackageSubscriptionService packageSubscriptions,
        IStudentWalletService walletService,
        IOptions<PaymentSettings> paymentSettings,
        IStringLocalizer<SharedResources> localizer) : base(localizer)
    {
        _participantRepo = participantRepo;
        _priceResolver = priceResolver;
        _iap = iap;
        _packageSubscriptions = packageSubscriptions;
        _walletService = walletService;
        _paymentSettings = paymentSettings.Value;
    }

    public async Task<Response<IapIntentResponseDto>> Handle(
        CreateIapIntentCommand request,
        CancellationToken cancellationToken)
    {
        var target = request.Data.Target ?? new IapIntentTargetDto();

        return target.Kind switch
        {
            IapTargetKind.Course => await HandleCourseAsync(target, request.UserId, cancellationToken),
            IapTargetKind.Package => await HandlePackageAsync(target, request.UserId, cancellationToken),
            IapTargetKind.WalletTopUp => await HandleWalletTopUpAsync(target, request.UserId, cancellationToken),
            _ => BadRequest<IapIntentResponseDto>("Unknown IAP target kind."),
        };
    }

    private async Task<Response<IapIntentResponseDto>> HandleCourseAsync(
        IapIntentTargetDto target, int userId, CancellationToken ct)
    {
        if (!target.ParticipantId.HasValue)
            return BadRequest<IapIntentResponseDto>("ParticipantId is required for a Course IAP intent.");

        var participantId = target.ParticipantId.Value;
        var participant = await _participantRepo.GetByIdForPaymentAsync(participantId, ct);
        if (participant == null)
            return NotFound<IapIntentResponseDto>("Enrollment participant not found.");

        var enrollment = participant.Enrollment;
        if (enrollment.PackageSubscriptionId.HasValue)
            return BadRequest<IapIntentResponseDto>("Course is part of a package — use PackageSubscription target instead.");

        if (enrollment.OwnerUserId != userId && enrollment.PaidByUserId != userId)
            return BadRequest<IapIntentResponseDto>("Only the enrollment payer can initiate payment.");

        var amountSar = _priceResolver.ResolveEnrollmentPayableAmount(enrollment);
        if (amountSar <= 0)
            return BadRequest<IapIntentResponseDto>("USE_MOCK_PAY");

        return BuildResponse(IapTargetKind.Course, participantId, userId, amountSar);
    }

    private async Task<Response<IapIntentResponseDto>> HandlePackageAsync(
        IapIntentTargetDto target, int userId, CancellationToken ct)
    {
        if (!target.PackageSubscriptionId.HasValue)
            return BadRequest<IapIntentResponseDto>("PackageSubscriptionId is required for a Package IAP intent.");

        var subscriptionId = target.PackageSubscriptionId.Value;
        decimal finalPrice;
        try
        {
            finalPrice = await _packageSubscriptions.GetPendingFinalPriceSarAsync(subscriptionId, userId, ct);
        }
        catch (Qalam.Service.Packages.PackageException ex)
        {
            return ex.Message switch
            {
                "PackageSubscriptionNotFound" => NotFound<IapIntentResponseDto>("Package subscription not found."),
                "PackageNotPayable" => BadRequest<IapIntentResponseDto>("Package subscription is not pending payment."),
                _ => BadRequest<IapIntentResponseDto>(ex.Message),
            };
        }

        if (finalPrice <= 0)
            return BadRequest<IapIntentResponseDto>("USE_MOCK_PAY");

        return BuildResponse(IapTargetKind.Package, subscriptionId, userId, finalPrice);
    }

    private async Task<Response<IapIntentResponseDto>> HandleWalletTopUpAsync(
        IapIntentTargetDto target, int userId, CancellationToken ct)
    {
        if (!target.AmountSar.HasValue)
            return BadRequest<IapIntentResponseDto>("AmountSar is required for a WalletTopUp IAP intent.");

        var amount = target.AmountSar.Value;
        var wallet = _paymentSettings.Wallet;
        if (amount < wallet.MinTopUp || amount > wallet.MaxTopUp)
            return BadRequest<IapIntentResponseDto>(
                $"Top-up amount must be between {wallet.MinTopUp:F2} and {wallet.MaxTopUp:F2} SAR.");

        // Ensure the wallet exists so the Confirm handler can resolve its id without a round-trip.
        var studentWallet = await _walletService.GetOrCreateAsync(userId, ct);

        return BuildResponse(IapTargetKind.WalletTopUp, studentWallet.Id, userId, amount);
    }

    private Response<IapIntentResponseDto> BuildResponse(
        IapTargetKind kind, int targetId, int userId, decimal amountSar)
    {
        var productId = _iap.ResolveProductId(amountSar);
        if (productId == null)
            return BadRequest<IapIntentResponseDto>(
                $"Amount {amountSar:F2} SAR exceeds the maximum IAP tier. Use card payment.");

        var token = _iap.CreateTransactionToken(new IapTokenClaims(kind, targetId, userId, productId, amountSar));

        return Success(entity: new IapIntentResponseDto
        {
            IapProductId = productId,
            TransactionToken = token,
            AmountSar = (double)amountSar,
        });
    }
}
