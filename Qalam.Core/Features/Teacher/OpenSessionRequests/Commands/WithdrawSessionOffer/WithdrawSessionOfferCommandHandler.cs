using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Qalam.Core.Bases;
using Qalam.Core.Resources.Shared;
using Qalam.Data.Entity.Common.Enums;
using Qalam.Data.Entity.Identity;
using Qalam.Infrastructure.Abstracts;
using Qalam.Service.Abstracts;

namespace Qalam.Core.Features.Teacher.OpenSessionRequests.Commands.WithdrawSessionOffer;

public class WithdrawSessionOfferCommandHandler : ResponseHandler,
    IRequestHandler<WithdrawSessionOfferCommand, Response<string>>
{
    private readonly ITeacherRepository _teacherRepo;
    private readonly IOpenSessionRequestRepository _requestRepo;
    private readonly IOpenSessionOfferRepository _offerRepo;
    private readonly IOpenSessionRequestTargetRepository _targetRepo;
    private readonly IOfferConversationService _conversationService;
    private readonly UserManager<User> _userManager;
    private readonly INotificationDispatcher _dispatcher;
    private readonly INotificationCopyFactory _copy;
    private readonly ILogger<WithdrawSessionOfferCommandHandler> _logger;

    public WithdrawSessionOfferCommandHandler(
        IStringLocalizer<SharedResources> localizer,
        ITeacherRepository teacherRepo,
        IOpenSessionRequestRepository requestRepo,
        IOpenSessionOfferRepository offerRepo,
        IOpenSessionRequestTargetRepository targetRepo,
        IOfferConversationService conversationService,
        UserManager<User> userManager,
        INotificationDispatcher dispatcher,
        INotificationCopyFactory copy,
        ILogger<WithdrawSessionOfferCommandHandler> logger) : base(localizer)
    {
        _teacherRepo = teacherRepo;
        _requestRepo = requestRepo;
        _offerRepo = offerRepo;
        _targetRepo = targetRepo;
        _conversationService = conversationService;
        _userManager = userManager;
        _dispatcher = dispatcher;
        _copy = copy;
        _logger = logger;
    }

    public async Task<Response<string>> Handle(WithdrawSessionOfferCommand request, CancellationToken cancellationToken)
    {
        var teacher = await _teacherRepo.GetByUserIdAsync(request.UserId);
        if (teacher == null || teacher.Status != TeacherStatus.Active)
            return Unauthorized<string>("Teacher account not active.");

        var offer = await _offerRepo.GetByIdForOwnerActionAsync(request.OfferId, teacher.Id, cancellationToken);
        if (offer == null)
            return NotFound<string>("Offer not found.");
        if (offer.Status != OpenSessionOfferStatus.Pending)
            return Conflict<string>("OFFER_NOT_PENDING");

        var now = DateTime.UtcNow;
        offer.Status = OpenSessionOfferStatus.Withdrawn;
        offer.WithdrawnAt = now;
        if (!string.IsNullOrWhiteSpace(request.Data.Reason))
            offer.RejectionReason = request.Data.Reason;
        offer.UpdatedAt = now;

        await _offerRepo.UpdateAsync(offer);
        await _offerRepo.SaveChangesAsync();

        // Return the request to Viewed so it leaves the "Offered" inbox tab and re-offer is discoverable.
        try
        {
            await _targetRepo.SetStatusAsync(
                offer.SessionRequestId,
                teacher.Id,
                OpenSessionRequestTargetStatus.Viewed,
                cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to reset target status after withdrawing offer {OfferId}.", offer.Id);
        }

        var summary = await _requestRepo.GetStatusSummaryAsync(offer.SessionRequestId, cancellationToken);
        var isOfferScoped = summary?.TargetedTeacherId == null;
        try
        {
            if (isOfferScoped)
            {
                // Broadcast: keep conversation tied to this (withdrawn) offer; post on that thread.
                await _conversationService.RecordOfferLifecycleEventAsync(
                    offer.SessionRequestId,
                    teacher.Id,
                    sessionOfferId: offer.Id,
                    isOfferScoped: true,
                    OfferMessageType.System,
                    "تم سحب العرض",
                    cancellationToken: cancellationToken);
            }
            else
            {
                // Targeted: same thread; clear offer pointer.
                await _conversationService.RecordOfferLifecycleEventAsync(
                    offer.SessionRequestId,
                    teacher.Id,
                    sessionOfferId: null,
                    isOfferScoped: false,
                    OfferMessageType.System,
                    "تم سحب العرض",
                    clearOfferPointerOnNull: true,
                    cancellationToken: cancellationToken);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to post withdraw system message for offer {OfferId}.", offer.Id);
        }
        if (summary != null)
        {
            var teacherName = await ResolveDisplayNameAsync(teacher.UserId);
            await _dispatcher.NotifyAsync(
                new[] { summary.RequestedByUserId },
                _copy.OfferWithdrawn(offer.Id, offer.SessionRequestId, teacherName),
                cancellationToken);
        }

        return Success(entity: "تم سحب العرض");
    }

    private async Task<string?> ResolveDisplayNameAsync(int? userId)
    {
        if (userId == null) return null;
        try
        {
            var user = await _userManager.FindByIdAsync(userId.Value.ToString());
            if (user == null) return null;
            var full = $"{user.FirstName} {user.LastName}".Trim();
            return string.IsNullOrWhiteSpace(full) ? null : full;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to resolve display name for user {UserId}.", userId);
            return null;
        }
    }
}
