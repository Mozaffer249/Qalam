using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Qalam.Core.Bases;
using Qalam.Core.Features.Student.OpenSessionRequests.Services;
using Qalam.Core.Resources.Shared;
using Qalam.Data.DTOs.OpenSessionRequests;
using Qalam.Infrastructure.context;
using Qalam.Service.Abstracts;
using Qalam.Service.Exceptions;

namespace Qalam.Core.Features.Student.OpenSessionRequests.Commands.AcceptSessionOffer;

public class AcceptSessionOfferCommandHandler
    : ResponseHandler, IRequestHandler<AcceptSessionOfferCommand, Response<AcceptSessionOfferResultDto>>
{
    private readonly ApplicationDBContext _db;
    private readonly IOpenSessionRequestAccessGuard _accessGuard;
    private readonly IOpenSessionOfferAcceptanceService _acceptanceService;
    private readonly INotificationDispatcher _dispatcher;
    private readonly INotificationCopyFactory _copy;
    private readonly ILogger<AcceptSessionOfferCommandHandler> _logger;

    public AcceptSessionOfferCommandHandler(
        IStringLocalizer<SharedResources> sharedLocalizer,
        ApplicationDBContext db,
        IOpenSessionRequestAccessGuard accessGuard,
        IOpenSessionOfferAcceptanceService acceptanceService,
        INotificationDispatcher dispatcher,
        INotificationCopyFactory copy,
        ILogger<AcceptSessionOfferCommandHandler> logger) : base(sharedLocalizer)
    {
        _db = db;
        _accessGuard = accessGuard;
        _acceptanceService = acceptanceService;
        _dispatcher = dispatcher;
        _copy = copy;
        _logger = logger;
    }

    public async Task<Response<AcceptSessionOfferResultDto>> Handle(
        AcceptSessionOfferCommand request,
        CancellationToken cancellationToken)
    {
        var offer = await _db.OpenSessionOffers
            .AsNoTracking()
            .Include(o => o.OpenSessionRequest)
            .FirstOrDefaultAsync(o => o.Id == request.OfferId, cancellationToken);

        if (offer?.OpenSessionRequest == null)
            return NotFound<AcceptSessionOfferResultDto>("العرض غير موجود");

        if (!await _accessGuard.CanActOnRequestAsync(request.UserId, offer.OpenSessionRequest, cancellationToken))
            return Unauthorized<AcceptSessionOfferResultDto>("Forbidden");

        try
        {
            var result = await _acceptanceService.AcceptAsync(request.OfferId, request.UserId, cancellationToken);
            await NotifyTeacherAsync(offer.TeacherId, offer.Id, offer.SessionRequestId, request.UserId, cancellationToken);
            return Success(entity: result);
        }
        catch (SessionSlotConflictException ex)
        {
            return Conflict<AcceptSessionOfferResultDto>(
                "SCHEDULE_CONFLICT",
                Meta: new OfferAvailabilityBlockMetaDto
                {
                    Sessions = ex.BlockedSessions.Select(m => new OfferAvailabilityBlockSessionDto
                    {
                        SessionId = m.SessionId,
                        SequenceNumber = m.SequenceNumber,
                        Status = m.Status,
                        ConflictWith = m.ConflictWith,
                    }).ToList(),
                });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest<AcceptSessionOfferResultDto>(ex.Message);
        }
    }

    private async Task NotifyTeacherAsync(
        int teacherId,
        int offerId,
        int requestId,
        int studentUserId,
        CancellationToken cancellationToken)
    {
        try
        {
            var teacherUserId = await _db.Teachers.AsNoTracking()
                .Where(t => t.Id == teacherId)
                .Select(t => (int?)t.UserId)
                .FirstOrDefaultAsync(cancellationToken);
            if (teacherUserId == null) return;

            var studentName = await _db.Users.AsNoTracking()
                .Where(u => u.Id == studentUserId)
                .Select(u => (u.FirstName ?? "") + " " + (u.LastName ?? ""))
                .FirstOrDefaultAsync(cancellationToken);

            await _dispatcher.NotifyAsync(
                new[] { teacherUserId.Value },
                _copy.OfferAccepted(offerId, requestId, studentName?.Trim()),
                cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to notify teacher about offer accept for offer {OfferId}.", offerId);
        }
    }
}
