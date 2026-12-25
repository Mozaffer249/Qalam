using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Localization;
using Qalam.Core.Bases;
using Qalam.Core.Resources.Shared;
using Qalam.Data.DTOs.OpenSessionRequests;
using Qalam.Data.Entity.Common.Enums;
using Qalam.Data.Entity.Identity;
using Qalam.Infrastructure.Abstracts;
using Qalam.Service.Abstracts;

namespace Qalam.Core.Features.Teacher.OpenSessionRequests.Commands.PostConversationMessage;

public class PostConversationMessageCommandHandler : ResponseHandler,
    IRequestHandler<PostConversationMessageCommand, Response<OfferConversationMessageDto>>
{
    private readonly IOfferConversationRepository _convRepo;
    private readonly IChatEmailNotifier _chatEmail;
    private readonly UserManager<User> _userManager;
    private readonly IUserPushFanoutService? _pushFanout;

    public PostConversationMessageCommandHandler(
        IStringLocalizer<SharedResources> localizer,
        IOfferConversationRepository convRepo,
        IChatEmailNotifier chatEmail,
        UserManager<User> userManager,
        IUserPushFanoutService? pushFanout = null) : base(localizer)
    {
        _convRepo = convRepo;
        _chatEmail = chatEmail;
        _userManager = userManager;
        _pushFanout = pushFanout;
    }

    public async Task<Response<OfferConversationMessageDto>> Handle(
        PostConversationMessageCommand request,
        CancellationToken cancellationToken)
    {
        var participant = await _convRepo.ResolveParticipantAsync(request.ConversationId, request.UserId, cancellationToken);
        if (participant == null)
            return Forbidden<OfferConversationMessageDto>("NOT_A_PARTICIPANT");

        var message = await _convRepo.AppendMessageAsync(
            request.ConversationId,
            senderUserId: request.UserId,
            OfferMessageType.Text,
            request.Data.Content,
            cancellationToken);

        var otherUserId = participant.CallerRole == ConversationCaller.Teacher
            ? participant.StudentUserId
            : participant.TeacherUserId;

        await _chatEmail.TryNotifyAsync(
            request.ConversationId,
            otherUserId,
            subject: "رسالة جديدة على محادثة عرضك",
            body: "وصلتك رسالة جديدة. افتح المحادثة لقراءتها والرد عليها.",
            cancellationToken);

        var sender = await _userManager.FindByIdAsync(request.UserId.ToString());
        var senderDisplayName = sender != null
            ? ((sender.FirstName ?? "") + " " + (sender.LastName ?? "")).Trim()
            : null;
        var dto = new OfferConversationMessageDto
        {
            Id = message.Id,
            Type = message.MessageType,
            SenderUserId = message.SenderUserId,
            SenderDisplayName = senderDisplayName,
            SenderRole = participant.CallerRole == ConversationCaller.Teacher ? "Teacher" : "Student",
            Content = message.Content,
            SentAt = message.SentAt
        };

        if (otherUserId > 0)
        {
            var content = request.Data.Content ?? string.Empty;
            var preview = content.Length > 120 ? content.Substring(0, 120) : content;

            if (_pushFanout != null)
            {
                var senderLabel = !string.IsNullOrWhiteSpace(senderDisplayName)
                    ? senderDisplayName!
                    : "رسالة جديدة";
                var pushData = new Dictionary<string, object>
                {
                    ["type"] = "conversation.message",
                    ["kind"] = "offer",
                    ["qalam_route"] = $"messages/{request.ConversationId}",
                    ["conversationId"] = request.ConversationId,
                    ["messageId"] = message.Id,
                };
                if (participant.SessionOfferId.HasValue)
                    pushData["offerId"] = participant.SessionOfferId.Value;

                await _pushFanout.PushToUserAsync(
                    otherUserId,
                    titleAr: senderLabel,
                    titleEn: "New message",
                    bodyAr: preview,
                    bodyEn: preview,
                    data: pushData,
                    cancellationToken);
            }
        }

        return Created(entity: dto);
    }
}
