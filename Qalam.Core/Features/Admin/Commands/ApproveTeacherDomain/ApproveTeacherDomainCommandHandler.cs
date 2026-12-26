using MediatR;
using Microsoft.Extensions.Localization;
using Qalam.Core.Bases;
using Qalam.Core.Resources.Shared;
using Qalam.Infrastructure.Abstracts;
using Qalam.Service.Abstracts;

namespace Qalam.Core.Features.Admin.Commands.ApproveTeacherDomain;

public class ApproveTeacherDomainCommandHandler : ResponseHandler,
    IRequestHandler<ApproveTeacherDomainCommand, Response<string>>
{
    private readonly ITeacherDomainApprovalService _domainApprovalService;
    private readonly ITeacherRegistrationCompletionService _completionService;
    private readonly ITeacherRepository _teacherRepository;
    private readonly INotificationDispatcher _dispatcher;
    private readonly INotificationCopyFactory _copy;

    public ApproveTeacherDomainCommandHandler(
        ITeacherDomainApprovalService domainApprovalService,
        ITeacherRegistrationCompletionService completionService,
        ITeacherRepository teacherRepository,
        INotificationDispatcher dispatcher,
        INotificationCopyFactory copy,
        IStringLocalizer<SharedResources> localizer) : base(localizer)
    {
        _domainApprovalService = domainApprovalService;
        _completionService = completionService;
        _teacherRepository = teacherRepository;
        _dispatcher = dispatcher;
        _copy = copy;
    }

    public async Task<Response<string>> Handle(
        ApproveTeacherDomainCommand request,
        CancellationToken cancellationToken)
    {
        var (success, error) = await _domainApprovalService.ApproveDomainAsync(
            request.TeacherId,
            request.DomainId,
            request.UserId,
            cancellationToken);

        if (!success)
            return BadRequest<string>(error ?? "Unable to approve domain.");

        await _completionService.RefreshTeacherStatusAfterReviewAsync(request.TeacherId, cancellationToken);

        var teacherUserIds = await _teacherRepository.GetUserIdsByTeacherIdsAsync(
            new[] { request.TeacherId }, cancellationToken);
        if (teacherUserIds.TryGetValue(request.TeacherId, out var teacherUserId))
        {
            await _dispatcher.NotifyAsync(
                new[] { teacherUserId },
                _copy.TeacherDomainApproved(request.DomainId, domainName: null),
                cancellationToken);
        }

        return Success<string>("Education domain approved for teacher");
    }
}
