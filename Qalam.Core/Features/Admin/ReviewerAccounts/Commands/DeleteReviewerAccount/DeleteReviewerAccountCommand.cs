using MediatR;
using Qalam.Core.Bases;

namespace Qalam.Core.Features.Admin.ReviewerAccounts.Commands.DeleteReviewerAccount;

public class DeleteReviewerAccountCommand : IRequest<Response<string>>
{
    public int Id { get; set; }
}
