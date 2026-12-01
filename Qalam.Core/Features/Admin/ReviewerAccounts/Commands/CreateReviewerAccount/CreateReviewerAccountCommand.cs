using MediatR;
using Qalam.Core.Bases;
using Qalam.Data.DTOs.Admin.ReviewerAccounts;

namespace Qalam.Core.Features.Admin.ReviewerAccounts.Commands.CreateReviewerAccount;

public class CreateReviewerAccountCommand : IRequest<Response<ReviewerAccountAdminDto>>
{
    public CreateReviewerAccountDto Data { get; set; } = null!;
}
