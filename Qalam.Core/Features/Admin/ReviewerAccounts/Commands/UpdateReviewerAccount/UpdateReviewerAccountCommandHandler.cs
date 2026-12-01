using MediatR;
using Microsoft.Extensions.Localization;
using Qalam.Core.Bases;
using Qalam.Core.Resources.Shared;
using Qalam.Data.DTOs.Admin.ReviewerAccounts;
using Qalam.Infrastructure.Abstracts;
using Qalam.Service.Abstracts;

namespace Qalam.Core.Features.Admin.ReviewerAccounts.Commands.UpdateReviewerAccount;

public class UpdateReviewerAccountCommandHandler : ResponseHandler,
    IRequestHandler<UpdateReviewerAccountCommand, Response<ReviewerAccountAdminDto>>
{
    private readonly IReviewerAccountRepository _repository;
    private readonly IReviewerAccountProvider _provider;

    public UpdateReviewerAccountCommandHandler(
        IReviewerAccountRepository repository,
        IReviewerAccountProvider provider,
        IStringLocalizer<SharedResources> localizer) : base(localizer)
    {
        _repository = repository;
        _provider = provider;
    }

    public async Task<Response<ReviewerAccountAdminDto>> Handle(
        UpdateReviewerAccountCommand request,
        CancellationToken cancellationToken)
    {
        var entity = await _repository.GetByIdWithUserAsync(request.Id, cancellationToken);
        if (entity == null)
            return NotFound<ReviewerAccountAdminDto>("Reviewer account not found");

        entity.Notes = string.IsNullOrWhiteSpace(request.Data.Notes) ? null : request.Data.Notes.Trim();
        entity.UpdatedAt = DateTime.UtcNow;
        await _repository.UpdateAsync(entity);

        return Success("Reviewer account updated", entity: _provider.ToAdminDto(entity));
    }
}
