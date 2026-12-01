using MediatR;
using Qalam.Core.Bases;
using Qalam.Data.DTOs.Admin.ReviewerAccounts;

namespace Qalam.Core.Features.Admin.ReviewerAccounts.Queries.ListReviewerAccounts;

public class ListReviewerAccountsQuery : IRequest<Response<List<ReviewerAccountAdminDto>>>
{
}
