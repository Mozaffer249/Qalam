using MediatR;
using Microsoft.Extensions.Localization;
using Qalam.Core.Bases;
using Qalam.Core.Resources.Shared;
using Qalam.Data.Entity.Common.Enums;
using Qalam.Service.Abstracts;

namespace Qalam.Core.Features.Messaging.Commands.SendTestPush;

public class SendTestPushCommandHandler : ResponseHandler,
    IRequestHandler<SendTestPushCommand, Response<string>>
{
    private readonly IPushNotificationService _push;

    public SendTestPushCommandHandler(
        IStringLocalizer<SharedResources> localizer,
        IPushNotificationService push) : base(localizer)
    {
        _push = push;
    }

    public async Task<Response<string>> Handle(
        SendTestPushCommand request,
        CancellationToken cancellationToken)
    {
        try
        {
            await _push.SendPushNotificationAsync(
                request.DeviceToken.Trim(),
                request.Title,
                request.Body,
                SendingStrategy.Direct,
                data: null);

            return Success<string>("delivered");
        }
        catch (Exception ex)
        {
            return BadRequest<string>($"Push send failed: {ex.Message}");
        }
    }
}
