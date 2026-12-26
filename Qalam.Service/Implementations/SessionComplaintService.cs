using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Qalam.Data.DTOs.Admin;
using Qalam.Data.Entity.Common.Enums;
using Qalam.Data.Entity.Complaint;
using Qalam.Data.Entity.Course;
using Qalam.Data.Helpers;
using Qalam.Infrastructure.Abstracts;
using Qalam.Infrastructure.context;
using Qalam.Service.Abstracts;

namespace Qalam.Service.Implementations;

public class SessionComplaintService : ISessionComplaintService
{
    private const long MaxAttachmentSizeBytes = 25 * 1024 * 1024;
    private static readonly string[] AllowedAttachmentExtensions =
        { ".pdf", ".png", ".jpg", ".jpeg", ".webp" };

    private readonly ISessionComplaintRepository _complaints;
    private readonly ICourseScheduleRepository _schedules;
    private readonly ISessionAuditService _audit;
    private readonly ITeacherEarningService _teacherEarning;
    private readonly IFileStorageService _fileStorage;
    private readonly IStoragePublicUrlProvider _storagePublicUrls;
    private readonly IComplaintResolutionOrchestrator _resolutionOrchestrator;
    private readonly ApplicationDBContext _db;
    private readonly ITeacherRepository? _teacherRepository;
    private readonly IStudentRepository? _studentRepository;
    private readonly INotificationDispatcher? _dispatcher;
    private readonly INotificationCopyFactory? _copy;

    public SessionComplaintService(
        ISessionComplaintRepository complaints,
        ICourseScheduleRepository schedules,
        ISessionAuditService audit,
        ITeacherEarningService teacherEarning,
        IFileStorageService fileStorage,
        IStoragePublicUrlProvider storagePublicUrls,
        IComplaintResolutionOrchestrator resolutionOrchestrator,
        ApplicationDBContext db,
        ITeacherRepository? teacherRepository = null,
        IStudentRepository? studentRepository = null,
        INotificationDispatcher? dispatcher = null,
        INotificationCopyFactory? copy = null)
    {
        _complaints = complaints;
        _schedules = schedules;
        _audit = audit;
        _teacherEarning = teacherEarning;
        _fileStorage = fileStorage;
        _storagePublicUrls = storagePublicUrls;
        _resolutionOrchestrator = resolutionOrchestrator;
        _db = db;
        _teacherRepository = teacherRepository;
        _studentRepository = studentRepository;
        _dispatcher = dispatcher;
        _copy = copy;
    }

    public Task<bool> HasBlockingComplaintAsync(int courseScheduleId, CancellationToken cancellationToken = default) =>
        _complaints.HasBlockingComplaintAsync(courseScheduleId, cancellationToken);

    public async Task<SessionComplaint> FileComplaintAsync(
        int courseScheduleId,
        int studentId,
        int userId,
        SessionComplaintReason reasonCode,
        string description,
        IReadOnlyList<IFormFile>? attachments,
        CancellationToken cancellationToken = default)
    {
        var schedule = await _schedules.GetWithParticipantsForComplaintAsync(courseScheduleId, cancellationToken)
            ?? throw new InvalidOperationException("Session not found.");

        if (!schedule.Enrollment.Participants.Any(p => p.StudentId == studentId))
            throw new InvalidOperationException("Student is not a participant in this enrollment.");

        if (await _complaints.HasOpenForStudentAsync(courseScheduleId, studentId, cancellationToken))
            throw new InvalidOperationException("An open complaint already exists for this session.");

        var teacherId = schedule.Enrollment.ApprovedByTeacherId > 0
            ? schedule.Enrollment.ApprovedByTeacherId
            : schedule.Enrollment.Course?.TeacherId ?? 0;
        if (teacherId <= 0 && schedule.Enrollment.CourseId.HasValue)
            teacherId = await _schedules.GetCourseTeacherIdAsync(schedule.Enrollment.CourseId.Value, cancellationToken);

        var complaint = new SessionComplaint
        {
            CourseScheduleId = courseScheduleId,
            EnrollmentId = schedule.EnrollmentId,
            StudentId = studentId,
            TeacherId = teacherId,
            ReasonCode = reasonCode,
            Description = description.Trim(),
            Status = SessionComplaintStatus.Open,
            FiledAt = DateTime.UtcNow,
            CreatedAt = DateTime.UtcNow,
        };
        await _complaints.AddComplaintAsync(complaint, cancellationToken);

        if (attachments != null)
        {
            foreach (var file in attachments.Where(f => f.Length > 0))
            {
                await SaveAndQueueAttachmentAsync(file, complaint.Id, userId, cancellationToken);
            }
        }

        await HoldEarningForScheduleAsync(courseScheduleId, cancellationToken);

        await MirrorToUnifiedHubAsync(complaint, userId, cancellationToken);

        await _audit.LogAsync(
            courseScheduleId,
            userId,
            "Student",
            SessionAuditActionType.ComplaintFiled,
            new { complaintId = complaint.Id, reasonCode = reasonCode.ToString() },
            cancellationToken);

        if (_dispatcher != null && _copy != null && _teacherRepository != null && teacherId > 0)
        {
            var teacherUserIds = await _teacherRepository.GetUserIdsByTeacherIdsAsync(
                new[] { teacherId }, cancellationToken);
            if (teacherUserIds.TryGetValue(teacherId, out var teacherUserId))
            {
                await _dispatcher.NotifyAsync(
                    new[] { teacherUserId },
                    _copy.ComplaintFiled(complaint.Id, courseScheduleId, studentName: null),
                    cancellationToken);
            }
        }

        return complaint;
    }

    public Task<SessionComplaintDetailDto?> GetComplaintAsync(
        int complaintId,
        int? studentId,
        CancellationToken cancellationToken = default) =>
        _complaints.GetDetailAsync(complaintId, studentId, cancellationToken);

    public Task<List<SessionComplaint>> ListForScheduleAsync(
        int courseScheduleId,
        CancellationToken cancellationToken = default) =>
        _complaints.ListForScheduleAsync(courseScheduleId, cancellationToken);

    public async Task AssignAsync(
        int scheduleId,
        int complaintId,
        int adminUserId,
        int assignedToUserId,
        CancellationToken cancellationToken = default)
    {
        var complaint = await GetTrackedComplaintAsync(complaintId, cancellationToken);
        if (complaint.CourseScheduleId != scheduleId)
            throw new InvalidOperationException("Complaint does not belong to this session.");

        complaint.AssignedToUserId = assignedToUserId;
        complaint.Status = SessionComplaintStatus.InReview;
        await _complaints.SaveChangesAsync(cancellationToken);
        await _audit.LogAsync(
            complaint.CourseScheduleId,
            adminUserId,
            "Admin",
            SessionAuditActionType.ComplaintStatusChanged,
            new { complaintId, status = complaint.Status.ToString(), assignedToUserId },
            cancellationToken);
    }

    public async Task RequestTeacherResponseAsync(
        int scheduleId,
        int complaintId,
        int adminUserId,
        CancellationToken cancellationToken = default)
    {
        var complaint = await GetTrackedComplaintAsync(complaintId, cancellationToken);
        if (complaint.CourseScheduleId != scheduleId)
            throw new InvalidOperationException("Complaint does not belong to this session.");

        complaint.RequiresTeacherResponse = true;
        complaint.Status = SessionComplaintStatus.AwaitingTeacher;
        await _complaints.SaveChangesAsync(cancellationToken);
        await _audit.LogAsync(
            complaint.CourseScheduleId,
            adminUserId,
            "Admin",
            SessionAuditActionType.ComplaintStatusChanged,
            new { complaintId, status = complaint.Status.ToString() },
            cancellationToken);
    }

    public Task<ComplaintResolvePreviewDto> GetResolvePreviewAsync(
        int scheduleId,
        int complaintId,
        SessionComplaintResolution resolutionCode,
        decimal? refundAmountOverride,
        int? paymentIdOverride,
        CancellationToken cancellationToken = default) =>
        _resolutionOrchestrator.GetPreviewAsync(
            scheduleId,
            complaintId,
            resolutionCode,
            refundAmountOverride,
            paymentIdOverride,
            cancellationToken);

    public Task ResolveAsync(
        int scheduleId,
        int complaintId,
        int adminUserId,
        SessionComplaintResolution resolutionCode,
        string? resolutionNotes,
        decimal? refundAmount,
        int? paymentId,
        CancellationToken cancellationToken = default) =>
        _resolutionOrchestrator.ResolveAsync(
            scheduleId,
            complaintId,
            adminUserId,
            resolutionCode,
            resolutionNotes,
            refundAmount,
            paymentId,
            cancellationToken);

    public async Task RespondAsTeacherAsync(
        int complaintId,
        int teacherId,
        string response,
        CancellationToken cancellationToken = default)
    {
        var complaint = await _complaints.GetByIdForTeacherTrackedAsync(complaintId, teacherId, cancellationToken)
            ?? throw new InvalidOperationException("Complaint not found.");

        if (!complaint.RequiresTeacherResponse)
            throw new InvalidOperationException("Teacher response is not requested for this complaint.");

        complaint.TeacherResponse = response.Trim();
        complaint.TeacherRespondedAt = DateTime.UtcNow;
        complaint.Status = SessionComplaintStatus.InReview;
        complaint.RequiresTeacherResponse = false;
        await _complaints.SaveChangesAsync(cancellationToken);

        await _audit.LogAsync(
            complaint.CourseScheduleId,
            teacherId,
            "Teacher",
            SessionAuditActionType.ComplaintStatusChanged,
            new { complaintId, action = "TeacherResponded" },
            cancellationToken);

        if (_dispatcher != null && _copy != null && _studentRepository != null && complaint.StudentId > 0)
        {
            var recipients = await _studentRepository.GetOwnerUserIdsForStudentsAsync(
                new[] { complaint.StudentId }, cancellationToken);
            if (recipients.Count > 0)
            {
                await _dispatcher.NotifyAsync(
                    recipients,
                    _copy.ComplaintTeacherResponded(complaint.Id, complaint.CourseScheduleId),
                    cancellationToken);
            }
        }
    }

    public async Task HoldEarningForScheduleAsync(int courseScheduleId, CancellationToken cancellationToken = default)
    {
        var line = await _complaints.GetActiveEarningLineForScheduleAsync(courseScheduleId, cancellationToken);
        if (line == null)
        {
            if (await _schedules.IsCompletedAsync(courseScheduleId, cancellationToken))
                await _teacherEarning.AccrueForCompletedScheduleAsync(
                    courseScheduleId,
                    TeacherEarningLineStatus.OnHold,
                    cancellationToken);
            return;
        }

        if (line.Status == TeacherEarningLineStatus.Pending)
        {
            line.Status = TeacherEarningLineStatus.OnHold;
            await _complaints.UpdateEarningLineAsync(line, cancellationToken);
        }
    }

    public async Task ReleaseEarningForScheduleAsync(int courseScheduleId, CancellationToken cancellationToken = default)
    {
        if (await HasBlockingComplaintAsync(courseScheduleId, cancellationToken))
            return;

        var line = await _complaints.GetOnHoldEarningLineForScheduleAsync(courseScheduleId, cancellationToken);
        if (line == null)
            return;

        line.Status = TeacherEarningLineStatus.Pending;
        await _complaints.UpdateEarningLineAsync(line, cancellationToken);
    }

    public async Task VoidEarningForScheduleAsync(int courseScheduleId, CancellationToken cancellationToken = default)
    {
        var line = await _complaints.GetActiveEarningLineForScheduleAsync(courseScheduleId, cancellationToken);
        if (line == null)
            return;

        line.Status = TeacherEarningLineStatus.Voided;
        await _complaints.UpdateEarningLineAsync(line, cancellationToken);
    }

    private async Task MirrorToUnifiedHubAsync(
        SessionComplaint legacy,
        int userId,
        CancellationToken cancellationToken)
    {
        if (await _db.Complaints.AnyAsync(c => c.LegacySessionComplaintId == legacy.Id, cancellationToken))
            return;

        var now = DateTime.UtcNow;
        var unified = new Complaint
        {
            SubjectType = ComplaintSubjectType.Session,
            CourseScheduleId = legacy.CourseScheduleId,
            EnrollmentId = legacy.EnrollmentId,
            ComplainantUserId = userId,
            ComplainantRole = ComplaintComplainantRole.Student,
            AffectedStudentId = legacy.StudentId,
            RespondentTeacherId = legacy.TeacherId > 0 ? legacy.TeacherId : null,
            ReasonCode = ComplaintRules.FromLegacySessionReason(legacy.ReasonCode),
            Description = legacy.Description,
            Status = ComplaintRules.FromLegacySessionStatus(legacy.Status),
            Priority = ComplaintPriority.Normal,
            FiledAt = legacy.FiledAt,
            CreatedAt = now,
            LegacySessionComplaintId = legacy.Id,
        };
        _db.Complaints.Add(unified);
        await _db.SaveChangesAsync(cancellationToken);

        var attachments = await _db.SessionComplaintAttachments.AsNoTracking()
            .Where(a => a.ComplaintId == legacy.Id)
            .ToListAsync(cancellationToken);
        foreach (var a in attachments)
        {
            _db.ComplaintAttachments.Add(new ComplaintAttachment
            {
                ComplaintId = unified.Id,
                FileUrl = a.FileUrl,
                FileName = a.FileName,
                ContentType = a.ContentType,
                UploadedByUserId = a.UploadedByUserId,
                UploadedAt = a.UploadedAt,
                CreatedAt = a.CreatedAt,
            });
        }

        if (attachments.Count > 0)
            await _db.SaveChangesAsync(cancellationToken);
    }

    private async Task<SessionComplaint> GetTrackedComplaintAsync(int complaintId, CancellationToken cancellationToken) =>
        await _complaints.GetByIdTrackedAsync(complaintId, cancellationToken)
        ?? throw new InvalidOperationException("Complaint not found.");

    private async Task SaveAndQueueAttachmentAsync(
        IFormFile file,
        int complaintId,
        int userId,
        CancellationToken cancellationToken)
    {
        if (!await _fileStorage.ValidateFileAsync(file, AllowedAttachmentExtensions, MaxAttachmentSizeBytes))
            throw new InvalidOperationException(
                "Invalid attachment — allowed: PDF/PNG/JPG/WEBP, max 25 MB.");

        var attachment = new SessionComplaintAttachment
        {
            ComplaintId = complaintId,
            FileName = file.FileName,
            ContentType = file.ContentType ?? "application/octet-stream",
            FileUrl = "pending",
            UploadedByUserId = userId,
            UploadedAt = DateTime.UtcNow,
            CreatedAt = DateTime.UtcNow,
        };
        await _complaints.AddAttachmentAsync(attachment, cancellationToken);

        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(ext))
            ext = ".bin";

        var storageKey = $"session-complaints/{complaintId}/{attachment.Id}{ext}";
        var ossPublicBase = _storagePublicUrls.GetLearningPublicBaseUrl();

        if (string.IsNullOrWhiteSpace(ossPublicBase))
            throw new InvalidOperationException(
                "Learning public base URL is not configured; cannot upload complaint attachments.");

        attachment.FileUrl = $"{ossPublicBase.TrimEnd('/')}/{storageKey}";
        await _complaints.SaveChangesAsync(cancellationToken);

        try
        {
            await _fileStorage.QueueSessionComplaintAttachmentUploadAsync(
                file, complaintId, attachment.Id, storageKey);
        }
        catch
        {
            await _complaints.RemoveAttachmentAsync(attachment.Id, cancellationToken);
            throw;
        }
    }
}
