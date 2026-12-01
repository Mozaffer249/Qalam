using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Qalam.Api.Base;
using Qalam.Core.Features.Admin.ReviewerAccounts.Commands.CreateReviewerAccount;
using Qalam.Core.Features.Admin.ReviewerAccounts.Commands.DeleteReviewerAccount;
using Qalam.Core.Features.Admin.ReviewerAccounts.Commands.SetReviewerAccountActive;
using Qalam.Core.Features.Admin.ReviewerAccounts.Commands.UpdateReviewerAccount;
using Qalam.Core.Features.Admin.ReviewerAccounts.Queries.GetReviewerAccountById;
using Qalam.Core.Features.Admin.ReviewerAccounts.Queries.ListReviewerAccounts;
using Qalam.Data.AppMetaData;
using Qalam.Data.DTOs.Admin.ReviewerAccounts;

namespace Qalam.Api.Controllers.Admin;

/// <summary>
/// SuperAdmin CRUD for app-store reviewer test accounts. A flagged user accepts
/// the fixed OTP test code in production without real SMS/email delivery.
/// </summary>
[ApiController]
[Route(Router.AdminReviewerAccounts)]
[Authorize(Roles = Roles.SuperAdmin)]
[Tags("Admin · Reviewer Accounts")]
public class ReviewerAccountsController : AppControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(List<ReviewerAccountAdminDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List()
    {
        return NewResult(await Mediator.Send(new ListReviewerAccountsQuery()));
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(ReviewerAccountAdminDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(int id)
    {
        return NewResult(await Mediator.Send(new GetReviewerAccountByIdQuery { Id = id }));
    }

    [HttpPost]
    [ProducesResponseType(typeof(ReviewerAccountAdminDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create([FromBody] CreateReviewerAccountDto data)
    {
        return NewResult(await Mediator.Send(new CreateReviewerAccountCommand { Data = data }));
    }

    [HttpPut("{id:int}")]
    [ProducesResponseType(typeof(ReviewerAccountAdminDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateReviewerAccountDto data)
    {
        return NewResult(await Mediator.Send(new UpdateReviewerAccountCommand { Id = id, Data = data }));
    }

    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Delete(int id)
    {
        return NewResult(await Mediator.Send(new DeleteReviewerAccountCommand { Id = id }));
    }

    [HttpPatch("{id:int}/active")]
    [ProducesResponseType(typeof(ReviewerAccountAdminDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SetActive(int id, [FromBody] SetReviewerAccountActiveDto data)
    {
        return NewResult(await Mediator.Send(new SetReviewerAccountActiveCommand { Id = id, Data = data }));
    }
}
