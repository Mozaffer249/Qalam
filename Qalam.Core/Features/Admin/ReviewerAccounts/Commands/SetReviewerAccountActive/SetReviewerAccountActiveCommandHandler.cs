using MediatR;
using Microsoft.Extensions.Localization;
using Qalam.Core.Bases;
using Qalam.Core.Resources.Shared;
using Qalam.Data.DTOs.Admin.ReviewerAccounts;
using Qalam.Infrastructure.Abstracts;
using Qalam.Service.Abstracts;

namespace Qalam.Core.Features.Admin.ReviewerAccounts.Commands.SetReviewerAccountActive;

public class SetReviewerAccountActiveCommandHandler : ResponseHandler,
    IRequestHandler<SetReviewerAccountActiveCommand, Response<ReviewerAccountAdminDto>>
{
    private readonly IReviewerAccountRepository _repository;
    private readonly IReviewerAccountProvider _provider;

    public SetReviewerAccountActiveCommandHandler(
        IReviewerAccountRepository repository,
        IReviewerAccountProvider provider,
        IStringLocalizer<SharedResources> localizer) : base(localizer)
    {
        _repository = repository;
        _provider = provider;
    }

    public async Task<Response<ReviewerAccountAdminDto>> Handle(
        SetReviewerAccountActiveCommand request,
        CancellationToken cancellationToken)
    {
        var entity = await _repository.GetByIdWithUserAsync(request.Id, cancellationToken);
        if (entity == null)
            return NotFound<ReviewerAccountAdminDto>("Reviewer account not found");

        entity.IsActive = request.Data.IsActive;
        entity.UpdatedAt = DateTime.UtcNow;
        await _repository.UpdateAsync(entity);

        return Success(entity: _provider.ToAdminDto(entity));
    }
}
