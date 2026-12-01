using MediatR;
using Qalam.Core.Bases;
using Qalam.Data.DTOs.Admin.ReviewerAccounts;

namespace Qalam.Core.Features.Admin.ReviewerAccounts.Queries.GetReviewerAccountById;

public class GetReviewerAccountByIdQuery : IRequest<Response<ReviewerAccountAdminDto>>
{
    public int Id { get; set; }
}
