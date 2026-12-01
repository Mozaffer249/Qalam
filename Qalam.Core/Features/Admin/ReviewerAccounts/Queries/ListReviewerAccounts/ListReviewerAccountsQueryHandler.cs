using MediatR;
using Microsoft.Extensions.Localization;
using Qalam.Core.Bases;
using Qalam.Core.Resources.Shared;
using Qalam.Data.DTOs.Admin.ReviewerAccounts;
using Qalam.Infrastructure.Abstracts;
using Qalam.Service.Abstracts;

namespace Qalam.Core.Features.Admin.ReviewerAccounts.Queries.ListReviewerAccounts;

public class ListReviewerAccountsQueryHandler : ResponseHandler,
    IRequestHandler<ListReviewerAccountsQuery, Response<List<ReviewerAccountAdminDto>>>
{
    private readonly IReviewerAccountRepository _repository;
    private readonly IReviewerAccountProvider _provider;

    public ListReviewerAccountsQueryHandler(
        IReviewerAccountRepository repository,
        IReviewerAccountProvider provider,
        IStringLocalizer<SharedResources> localizer) : base(localizer)
    {
        _repository = repository;
        _provider = provider;
    }

    public async Task<Response<List<ReviewerAccountAdminDto>>> Handle(
        ListReviewerAccountsQuery request,
        CancellationToken cancellationToken)
    {
        var entities = await _repository.ListWithUserAsync(cancellationToken);
        var dtos = entities.Select(_provider.ToAdminDto).ToList();
        return Success(entity: dtos);
    }
}
