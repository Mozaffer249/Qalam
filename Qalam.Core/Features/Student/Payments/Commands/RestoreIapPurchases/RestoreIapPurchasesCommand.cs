using MediatR;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Qalam.Core.Bases;
using Qalam.Core.Contracts;
using Qalam.Data.DTOs.Payment;

namespace Qalam.Core.Features.Student.Payments.Commands.RestoreIapPurchases;

public class RestoreIapPurchasesCommand : IRequest<Response<RestoreIapPurchasesResultDto>>, IAuthenticatedRequest
{
    [BindNever]
    public int UserId { get; set; }

    public RestoreIapPurchasesRequestDto Data { get; set; } = null!;
}
