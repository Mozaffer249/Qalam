using MediatR;
using Qalam.Core.Bases;
using Qalam.Data.DTOs.Admin.ReviewerAccounts;

namespace Qalam.Core.Features.Admin.ReviewerAccounts.Commands.UpdateReviewerAccount;

public class UpdateReviewerAccountCommand : IRequest<Response<ReviewerAccountAdminDto>>
{
    public int Id { get; set; }
    public UpdateReviewerAccountDto Data { get; set; } = null!;
}
