using MediatR;
using Microsoft.Extensions.Localization;
using Qalam.Core.Bases;
using Qalam.Core.Resources.Shared;
using Qalam.Data.DTOs.Admin.ReviewerAccounts;
using Qalam.Infrastructure.Abstracts;
using Qalam.Service.Abstracts;

namespace Qalam.Core.Features.Admin.ReviewerAccounts.Queries.GetReviewerAccountById;

public class GetReviewerAccountByIdQueryHandler : ResponseHandler,
    IRequestHandler<GetReviewerAccountByIdQuery, Response<ReviewerAccountAdminDto>>
{
    private readonly IReviewerAccountRepository _repository;
    private readonly IReviewerAccountProvider _provider;

    public GetReviewerAccountByIdQueryHandler(
        IReviewerAccountRepository repository,
        IReviewerAccountProvider provider,
        IStringLocalizer<SharedResources> localizer) : base(localizer)
    {
        _repository = repository;
        _provider = provider;
    }

    public async Task<Response<ReviewerAccountAdminDto>> Handle(
        GetReviewerAccountByIdQuery request,
        CancellationToken cancellationToken)
    {
        var entity = await _repository.GetByIdWithUserAsync(request.Id, cancellationToken);
        if (entity == null)
            return NotFound<ReviewerAccountAdminDto>("Reviewer account not found");

        return Success(entity: _provider.ToAdminDto(entity));
    }
}
