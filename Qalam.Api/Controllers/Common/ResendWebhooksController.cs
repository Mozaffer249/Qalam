using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Qalam.Data.AppMetaData;
using Qalam.Service.Abstracts;

namespace Qalam.Api.Controllers.Common;

/// <summary>
/// Thin receiver for Resend email webhooks (delivered/bounced/complained/...). Signature
/// verification and domain effects (suppression, delivery tracking) live in IResendWebhookService.
/// Reads the RAW body — Svix signatures are computed over the exact bytes, so we must not
/// re-serialize parsed JSON.
/// </summary>
[ApiController]
[AllowAnonymous]
public class ResendWebhooksController : ControllerBase
{
    private readonly IResendWebhookService _webhookService;

    public ResendWebhooksController(IResendWebhookService webhookService)
    {
        _webhookService = webhookService;
    }

    [HttpPost(Router.ResendWebhook)]
    [Consumes("application/json")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Receive(CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(Request.Body, Encoding.UTF8, leaveOpen: true);
        var rawBody = await reader.ReadToEndAsync(cancellationToken);

        var headers = Request.Headers.ToDictionary(
            h => h.Key,
            h => h.Value.ToString(),
            StringComparer.OrdinalIgnoreCase);

        var result = await _webhookService.HandleAsync(rawBody, headers, cancellationToken);

        return result.Status switch
        {
            ResendWebhookStatus.InvalidSignature => Unauthorized(new { message = result.Message }),
            ResendWebhookStatus.BadRequest => BadRequest(new { message = result.Message }),
            ResendWebhookStatus.NotConfigured => StatusCode(StatusCodes.Status503ServiceUnavailable, new { message = result.Message }),
            _ => Ok(new { message = result.Message })
        };
    }
}
