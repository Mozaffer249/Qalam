using MediatR;
using Qalam.Core.Bases;
using Qalam.Data.DTOs.Admin.ReviewerAccounts;

namespace Qalam.Core.Features.Admin.ReviewerAccounts.Commands.SetReviewerAccountActive;

public class SetReviewerAccountActiveCommand : IRequest<Response<ReviewerAccountAdminDto>>
{
    public int Id { get; set; }
    public SetReviewerAccountActiveDto Data { get; set; } = null!;
}
