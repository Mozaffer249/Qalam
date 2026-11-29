using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Qalam.Core.Bases;
using Qalam.Core.Features.Student.Payments.Commands.ConfirmIapPayment;
using Qalam.Core.Resources.Shared;
using Qalam.Data.DTOs.Payment;
using Qalam.Data.Entity.Common.Enums;
using Qalam.Data.Entity.Packages;
using Qalam.Data.Helpers;
using Qalam.Infrastructure.Abstracts;
using Qalam.Infrastructure.context;

namespace Qalam.Core.Features.Student.Payments.Commands.RestoreIapPurchases;

public class RestoreIapPurchasesCommandHandler : ResponseHandler,
    IRequestHandler<RestoreIapPurchasesCommand, Response<RestoreIapPurchasesResultDto>>
{
    private readonly IPaymentRepository _paymentRepo;
    private readonly ApplicationDBContext _db;
    private readonly IMediator _mediator;

    public RestoreIapPurchasesCommandHandler(
        IPaymentRepository paymentRepo,
        ApplicationDBContext db,
        IMediator mediator,
        IStringLocalizer<SharedResources> localizer) : base(localizer)
    {
        _paymentRepo = paymentRepo;
        _db = db;
        _mediator = mediator;
    }

    public async Task<Response<RestoreIapPurchasesResultDto>> Handle(
        RestoreIapPurchasesCommand request,
        CancellationToken cancellationToken)
    {
        var items = request.Data?.Items ?? new List<RestoreIapTransactionDto>();
        var results = new List<RestoreIapItemResultDto>(items.Count);

        foreach (var item in items)
        {
            if (string.IsNullOrWhiteSpace(item.TransactionId))
            {
                results.Add(new RestoreIapItemResultDto
                {
                    TransactionId = item.TransactionId,
                    Status = RestoreIapStatus.Rejected,
                    Message = "Missing transactionId.",
                });
                continue;
            }

            var existing = await _paymentRepo.GetByProviderTransactionIdAsync(item.TransactionId, cancellationToken);

            if (existing != null && existing.PaymentProvider == AppleIapSettings.ProviderName)
            {
                if (existing.PayerUserId != request.UserId)
                {
                    results.Add(new RestoreIapItemResultDto
                    {
                        TransactionId = item.TransactionId,
                        Status = RestoreIapStatus.Rejected,
                        Message = "Transaction belongs to a different user.",
                    });
                    continue;
                }

                if (existing.Status == PaymentStatus.Refunded)
                {
                    results.Add(new RestoreIapItemResultDto
                    {
                        TransactionId = item.TransactionId,
                        Status = RestoreIapStatus.Refunded,
                    });
                    continue;
                }

                if (existing.Status == PaymentStatus.Succeeded)
                {
                    var applied = DescribeApplied(existing);
                    results.Add(new RestoreIapItemResultDto
                    {
                        TransactionId = item.TransactionId,
                        Status = RestoreIapStatus.AlreadyApplied,
                        AppliedKind = applied.Kind,
                        AppliedTargetId = applied.TargetId,
                    });
                    continue;
                }

                // Pending (never confirmed) — fall through to recover.
            }

            // No local Payment yet: we need the original intent token to rebuild the target.
            if (string.IsNullOrWhiteSpace(item.TransactionToken))
            {
                results.Add(new RestoreIapItemResultDto
                {
                    TransactionId = item.TransactionId,
                    Status = RestoreIapStatus.Unknown,
                    Message = "Transaction has no local record and no transactionToken to recover from.",
                });
                continue;
            }

            var confirm = new ConfirmIapPaymentCommand
            {
                UserId = request.UserId,
                Data = new ConfirmIapPaymentRequestDto
                {
                    TransactionId = item.TransactionId,
                    TransactionToken = item.TransactionToken,
                },
            };

            var confirmResp = await _mediator.Send(confirm, cancellationToken);
            if (confirmResp.Succeeded)
            {
                // Re-read to describe what got applied.
                var created = await _paymentRepo.GetByProviderTransactionIdAsync(item.TransactionId, cancellationToken);
                var applied = DescribeApplied(created);
                results.Add(new RestoreIapItemResultDto
                {
                    TransactionId = item.TransactionId,
                    Status = RestoreIapStatus.Recovered,
                    AppliedKind = applied.Kind,
                    AppliedTargetId = applied.TargetId,
                });
            }
            else
            {
                results.Add(new RestoreIapItemResultDto
                {
                    TransactionId = item.TransactionId,
                    Status = RestoreIapStatus.Rejected,
                    Message = confirmResp.Message,
                });
            }
        }

        var summary = await BuildSummaryAsync(request.UserId, cancellationToken);

        return Success(entity: new RestoreIapPurchasesResultDto
        {
            Results = results,
            Summary = summary,
        });
    }

    private static (IapTargetKind? Kind, int? TargetId) DescribeApplied(Qalam.Data.Entity.Payment.Payment? payment)
    {
        if (payment == null) return (null, null);
        var item = payment.PaymentItems.FirstOrDefault();
        if (item == null) return (null, null);

        return item.ItemType switch
        {
            PaymentItemType.CourseEnrollment => (IapTargetKind.Course, item.ReferenceId),
            PaymentItemType.PackageSubscription => (IapTargetKind.Package, item.ReferenceId),
            PaymentItemType.WalletTopUp => (IapTargetKind.WalletTopUp, item.ReferenceId),
            _ => ((IapTargetKind?)null, (int?)null),
        };
    }

    private async Task<RestoreIapSummaryDto> BuildSummaryAsync(int userId, CancellationToken ct)
    {
        var walletBalance = await _db.StudentWallets
            .AsNoTracking()
            .Where(w => w.UserId == userId)
            .Select(w => (decimal?)w.Balance)
            .FirstOrDefaultAsync(ct) ?? 0m;

        var activeEnrollments = await _db.Enrollments
            .AsNoTracking()
            .Where(e => (e.OwnerUserId == userId || e.PaidByUserId == userId)
                        && e.EnrollmentStatus == EnrollmentStatus.Active)
            .CountAsync(ct);

        var activePackages = await _db.PackageSubscriptions
            .AsNoTracking()
            .Where(p => p.PayerUserId == userId
                        && p.Status == PackageSubscriptionStatus.Active)
            .CountAsync(ct);

        return new RestoreIapSummaryDto
        {
            WalletBalanceSar = walletBalance,
            ActiveEnrollmentCount = activeEnrollments,
            ActivePackageCount = activePackages,
        };
    }
}
