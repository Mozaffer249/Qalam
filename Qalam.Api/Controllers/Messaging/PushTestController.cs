using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Qalam.Api.Base;
using Qalam.Core.Features.Messaging.Commands.SendTestPush;
using Qalam.Data.AppMetaData;

namespace Qalam.Api.Controllers.Messaging;

/// <summary>Developer-facing endpoint: fire a push at a raw FCM token to verify the pipeline.</summary>
[ApiController]
[Authorize]
[Tags("Messaging · Push Test")]
public class PushTestController : AppControllerBase
{
    [HttpPost(Router.MessagingPushTest)]
    [ProducesResponseType(typeof(string), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> SendTestPush([FromBody] SendTestPushCommand command)
        => NewResult(await Mediator.Send(command));
}
