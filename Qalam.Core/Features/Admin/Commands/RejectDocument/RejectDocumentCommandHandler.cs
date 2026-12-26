using MediatR;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Qalam.Core.Bases;
using Qalam.Core.Resources.Shared;
using Qalam.Data.Entity.Common.Enums;
using Qalam.Infrastructure.Abstracts;
using Qalam.Service.Abstracts;

namespace Qalam.Core.Features.Admin.Commands.RejectDocument;

public class RejectDocumentCommandHandler : ResponseHandler,
	IRequestHandler<RejectDocumentCommand, Response<string>>
{
	private readonly ITeacherDocumentRepository _documentRepository;
	private readonly ITeacherRegistrationCompletionService _completionService;
	private readonly ITeacherRepository _teacherRepository;
	private readonly INotificationDispatcher _dispatcher;
	private readonly INotificationCopyFactory _copy;
	private readonly ILogger<RejectDocumentCommandHandler> _logger;

	public RejectDocumentCommandHandler(
		ITeacherDocumentRepository documentRepository,
		ITeacherRegistrationCompletionService completionService,
		ITeacherRepository teacherRepository,
		INotificationDispatcher dispatcher,
		INotificationCopyFactory copy,
		ILogger<RejectDocumentCommandHandler> logger,
		IStringLocalizer<SharedResources> localizer) : base(localizer)
	{
		_documentRepository = documentRepository;
		_completionService = completionService;
		_teacherRepository = teacherRepository;
		_dispatcher = dispatcher;
		_copy = copy;
		_logger = logger;
	}

	public async Task<Response<string>> Handle(
		RejectDocumentCommand request,
		CancellationToken cancellationToken)
	{
		try
		{
			_logger.LogInformation(
				"Admin {AdminId} attempting to reject document {DocumentId} for teacher {TeacherId} with reason: {Reason}",
				request.UserId,
				request.DocumentId,
				request.TeacherId,
				request.Reason);

			// Get the document
			var document = await _documentRepository.GetByIdAsync(request.DocumentId);
			if (document == null || document.TeacherId != request.TeacherId)
			{
				_logger.LogWarning(
					"Document {DocumentId} not found for teacher {TeacherId}",
					request.DocumentId,
					request.TeacherId);
				return NotFound<string>("Document not found");
			}

			// Update document status to rejected
			document.VerificationStatus = DocumentVerificationStatus.Rejected;
			document.ReviewedByAdminId = request.UserId;
			document.ReviewedAt = DateTime.UtcNow;
			document.RejectionReason = request.Reason;

			await _documentRepository.UpdateAsync(document);
			await _documentRepository.SaveChangesAsync();

			await _completionService.SyncSubmissionStatusFromDocumentAsync(
				request.DocumentId,
				DocumentVerificationStatus.Rejected,
				request.UserId,
				request.Reason,
				cancellationToken);

			await _completionService.RefreshTeacherStatusAfterReviewAsync(request.TeacherId, cancellationToken);

			_logger.LogInformation(
				"Document {DocumentId} rejected by admin {AdminId}: {Reason}",
				request.DocumentId,
				request.UserId,
				request.Reason);

			var teacherUserIds = await _teacherRepository.GetUserIdsByTeacherIdsAsync(
				new[] { request.TeacherId }, cancellationToken);
			if (teacherUserIds.TryGetValue(request.TeacherId, out var teacherUserId))
			{
				await _dispatcher.NotifyAsync(
					new[] { teacherUserId },
					_copy.TeacherDocumentRejected(document.Id, document.CertificateTitle, request.Reason),
					cancellationToken);
			}

			return Success<string>("Document rejected successfully. Teacher will be notified to re-upload.");
		}
		catch (Exception ex)
		{
			_logger.LogError(
				ex,
				"Error rejecting document {DocumentId} for teacher {TeacherId}",
				request.DocumentId,
				request.TeacherId);
			return BadRequest<string>("Failed to reject document");
		}
	}
}
