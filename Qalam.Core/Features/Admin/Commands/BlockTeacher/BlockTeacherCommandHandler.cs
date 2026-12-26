using MediatR;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Qalam.Core.Bases;
using Qalam.Core.Resources.Shared;
using Qalam.Infrastructure.Abstracts;
using Qalam.Service.Abstracts;

namespace Qalam.Core.Features.Admin.Commands.BlockTeacher;

public class BlockTeacherCommandHandler : ResponseHandler,
	IRequestHandler<BlockTeacherCommand, Response<string>>
{
	private readonly ITeacherManagementService _teacherManagementService;
	private readonly ITeacherRepository _teacherRepository;
	private readonly INotificationDispatcher _dispatcher;
	private readonly INotificationCopyFactory _copy;
	private readonly ILogger<BlockTeacherCommandHandler> _logger;

	public BlockTeacherCommandHandler(
		ITeacherManagementService teacherManagementService,
		ITeacherRepository teacherRepository,
		INotificationDispatcher dispatcher,
		INotificationCopyFactory copy,
		ILogger<BlockTeacherCommandHandler> logger,
		IStringLocalizer<SharedResources> localizer) : base(localizer)
	{
		_teacherManagementService = teacherManagementService;
		_teacherRepository = teacherRepository;
		_dispatcher = dispatcher;
		_copy = copy;
		_logger = logger;
	}

	public async Task<Response<string>> Handle(
		BlockTeacherCommand request,
		CancellationToken cancellationToken)
	{
		try
		{
			_logger.LogInformation(
				"Admin {AdminId} toggling block for teacher {TeacherId}{Reason}",
				request.UserId,
				request.TeacherId,
				string.IsNullOrEmpty(request.Reason) ? "" : $" with reason: {request.Reason}");

			var (success, isBlocked, message) = await _teacherManagementService.ToggleBlockTeacherAsync(
				request.TeacherId,
				request.UserId,
				request.Reason);

			if (!success)
				return NotFound<string>(message);

			var teacherUserIds = await _teacherRepository.GetUserIdsByTeacherIdsAsync(
				new[] { request.TeacherId }, cancellationToken);
			if (teacherUserIds.TryGetValue(request.TeacherId, out var teacherUserId))
			{
				var content = isBlocked
					? _copy.TeacherAccountBlocked(request.Reason)
					: _copy.TeacherAccountUnblocked();
				await _dispatcher.NotifyAsync(new[] { teacherUserId }, content, cancellationToken);
			}

			return Success<string>(message);
		}
		catch (Exception ex)
		{
			_logger.LogError(
				ex,
				"Error toggling block for teacher {TeacherId}",
				request.TeacherId);
			return BadRequest<string>("Failed to update teacher account block status");
		}
	}
}
