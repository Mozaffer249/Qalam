using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Localization;
using Qalam.Core.Bases;
using Qalam.Core.Resources.Shared;
using Qalam.Data.Entity.Identity;
using Qalam.Infrastructure.Abstracts;

namespace Qalam.Core.Features.Admin.ReviewerAccounts.Commands.DeleteReviewerAccount;

public class DeleteReviewerAccountCommandHandler : ResponseHandler,
    IRequestHandler<DeleteReviewerAccountCommand, Response<string>>
{
    private readonly IReviewerAccountRepository _repository;
    private readonly UserManager<User> _userManager;

    public DeleteReviewerAccountCommandHandler(
        IReviewerAccountRepository repository,
        UserManager<User> userManager,
        IStringLocalizer<SharedResources> localizer) : base(localizer)
    {
        _repository = repository;
        _userManager = userManager;
    }

    public async Task<Response<string>> Handle(
        DeleteReviewerAccountCommand request,
        CancellationToken cancellationToken)
    {
        var entity = await _repository.GetByIdWithUserAsync(request.Id, cancellationToken);
        if (entity == null)
            return NotFound<string>("Reviewer account not found");

        // The ReviewerAccount row has a cascade FK on UserId, so deleting the User removes
        // this row and the Student profile tied to it in one shot.
        var user = await _userManager.FindByIdAsync(entity.UserId.ToString());
        if (user != null)
        {
            var result = await _userManager.DeleteAsync(user);
            if (!result.Succeeded)
                return BadRequest<string>(string.Join("; ", result.Errors.Select(e => e.Description)));
        }
        else
        {
            await _repository.DeleteAsync(entity);
        }

        return Success(entity: "Reviewer account deleted");
    }
}
