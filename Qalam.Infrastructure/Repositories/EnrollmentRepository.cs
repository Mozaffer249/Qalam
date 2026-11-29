using Microsoft.EntityFrameworkCore;
using Qalam.Data.Entity.Common.Enums;
using Qalam.Data.Entity.Course;
using Qalam.Infrastructure.Abstracts;
using Qalam.Infrastructure.context;
using Qalam.Infrastructure.InfrastructureBases;

namespace Qalam.Infrastructure.Repositories;

public class EnrollmentRepository : GenericRepositoryAsync<Enrollment>, IEnrollmentRepository
{
    private readonly ApplicationDBContext _context;

    public EnrollmentRepository(ApplicationDBContext context) : base(context)
    {
        _context = context;
    }

    public IQueryable<Enrollment> GetByStudentIdQueryable(int studentId)
        => GetByStudentIdsQueryable([studentId]);

    public IQueryable<Enrollment> GetByStudentIdsQueryable(IReadOnlyCollection<int> studentIds)
    {
        if (studentIds == null || studentIds.Count == 0)
            return _context.Enrollments.AsNoTracking().Where(_ => false);

        return _context.Enrollments
            .AsNoTracking()
            .Where(e => e.Participants.Any(p => studentIds.Contains(p.StudentId)))
            .Include(e => e.Course)
                .ThenInclude(c => c.TeachingMode)
            .Include(e => e.Course)
                .ThenInclude(c => c.SessionType)
            .Include(e => e.Course)
                .ThenInclude(c => c.TeacherSubject)
                    .ThenInclude(ts => ts.Subject)
            .Include(e => e.Course)
                .ThenInclude(c => c.Sessions)
            .Include(e => e.PricingSnapshot)
            .Include(e => e.EnrollmentRequest)
            .Include(e => e.ApprovedByTeacher)
                .ThenInclude(t => t.User)
            .Include(e => e.LeaderStudent)
                .ThenInclude(s => s.User)
            .Include(e => e.Participants)
                .ThenInclude(p => p.Student)
                    .ThenInclude(s => s.User)
            .Include(e => e.CourseSchedules)
                .ThenInclude(cs => cs.TeacherAvailability)
                    .ThenInclude(ta => ta.TimeSlot)
            .OrderByDescending(e => e.ApprovedAt);
    }

    public async Task<List<Enrollment>> GetExpiredPendingPaymentAsync(DateTime now, CancellationToken ct)
    {
        return await _context.Enrollments
            .Where(e => e.EnrollmentStatus == EnrollmentStatus.PendingPayment
                     && e.PackageSubscriptionId == null
                     && e.PaymentDeadline != null
                     && e.PaymentDeadline < now)
            .Include(e => e.Participants)
            .ToListAsync(ct);
    }

    public async Task<Enrollment?> GetByIdForPaymentAsync(int id, CancellationToken ct)
    {
        return await _context.Enrollments
            .Include(e => e.Course).ThenInclude(c => c.SessionType)
            .Include(e => e.Course).ThenInclude(c => c.TeachingMode)
            .Include(e => e.Course).ThenInclude(c => c.Sessions)
            .Include(e => e.Participants).ThenInclude(p => p.Student).ThenInclude(s => s.User)
            .Include(e => e.Participants).ThenInclude(p => p.Student).ThenInclude(s => s.Guardian)
            .Include(e => e.PricingSnapshot)
            .Include(e => e.EnrollmentRequest!)
            .Include(e => e.EnrollmentRequest!).ThenInclude(r => r.SelectedAvailabilities)
                .ThenInclude(sa => sa.TeacherAvailability)
                    .ThenInclude(ta => ta.TimeSlot)
            .Include(e => e.EnrollmentRequest!).ThenInclude(r => r.SelectedAvailabilities)
                .ThenInclude(sa => sa.TeacherAvailability)
                    .ThenInclude(ta => ta.DayOfWeek)
            .Include(e => e.EnrollmentRequest!).ThenInclude(r => r.ProposedSessions)
            .Include(e => e.EnrollmentRequest!).ThenInclude(r => r.SelectedSessionSlots)
                .ThenInclude(ss => ss.TeacherAvailability)
                    .ThenInclude(ta => ta.TimeSlot)
            .Include(e => e.EnrollmentRequest!).ThenInclude(r => r.SelectedSessionSlots)
                .ThenInclude(ss => ss.TeacherAvailability)
                    .ThenInclude(ta => ta.DayOfWeek)
            .Include(e => e.SelectedSessionSlots)
                .ThenInclude(ss => ss.TeacherAvailability)
                    .ThenInclude(ta => ta.TimeSlot)
            .Include(e => e.SelectedSessionSlots)
                .ThenInclude(ss => ss.TeacherAvailability)
                    .ThenInclude(ta => ta.DayOfWeek)
            .Include(e => e.OpenSessionRequest!)
                .ThenInclude(r => r.Sessions)
            .Include(e => e.OpenSessionRequest!)
                .ThenInclude(r => r.Subject)
            .Include(e => e.CourseSchedules)
            .FirstOrDefaultAsync(e => e.Id == id, ct);
    }

    public async Task AcquirePaymentConfirmationLockAsync(int enrollmentId, CancellationToken ct)
    {
        if (!_context.Database.IsRelational())
            return;

        var resource = $"enrollment-payment-confirm-{enrollmentId}";
        await _context.Database.ExecuteSqlInterpolatedAsync(
            $"""
             DECLARE @result int;
             EXEC @result = sp_getapplock @Resource = {resource}, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 30000;
             IF @result < 0 THROW 50001, 'Could not acquire payment confirmation lock.', 1;
             """,
            ct);
    }

    public async Task<(EnrollmentStatus Status, int ScheduleCount)> GetCommittedActivationStateAsync(
        int enrollmentId,
        CancellationToken ct)
    {
        var status = await _context.Enrollments
            .AsNoTracking()
            .Where(e => e.Id == enrollmentId)
            .Select(e => e.EnrollmentStatus)
            .FirstOrDefaultAsync(ct);
        var scheduleCount = await _context.CourseSchedules
            .AsNoTracking()
            .CountAsync(s => s.EnrollmentId == enrollmentId
                             && s.Status != ScheduleStatus.Cancelled
                             && s.Status != ScheduleStatus.Rescheduled, ct);
        return (status, scheduleCount);
    }

    public async Task<Enrollment?> GetByIdWithParticipantsAsync(int id, CancellationToken ct)
    {
        return await _context.Enrollments
            .AsNoTracking()
            .Include(e => e.Course).ThenInclude(c => c.SessionType)
            .Include(e => e.Course).ThenInclude(c => c.TeachingMode)
            .Include(e => e.ApprovedByTeacher).ThenInclude(t => t.User)
            .Include(e => e.LeaderStudent).ThenInclude(s => s!.User)
            .Include(e => e.Participants).ThenInclude(p => p.Student).ThenInclude(s => s.User)
            .FirstOrDefaultAsync(e => e.Id == id, ct);
    }

    public IQueryable<Enrollment> GetTeacherListQueryable(int teacherId)
    {
        return _context.Enrollments
            .AsNoTracking()
            .Include(e => e.Course!).ThenInclude(c => c.TeachingMode)
            .Include(e => e.Course!).ThenInclude(c => c.SessionType)
            .Include(e => e.Course!).ThenInclude(c => c.TeacherSubject).ThenInclude(ts => ts.Subject)
            .Include(e => e.LeaderStudent).ThenInclude(s => s!.User)
            .Include(e => e.Participants).ThenInclude(p => p.Student).ThenInclude(s => s.User)
            .Include(e => e.CourseSchedules).ThenInclude(cs => cs.Attendances)
            .Include(e => e.CourseSchedules).ThenInclude(cs => cs.TeacherAvailability).ThenInclude(ta => ta.TimeSlot)
            .Include(e => e.EnrollmentRequest)
            .Include(e => e.PricingSnapshot)
            .Include(e => e.OpenSessionRequest!).ThenInclude(r => r.Subject)
            .Include(e => e.OpenSessionRequest!).ThenInclude(r => r.TeachingMode)
            .Where(e => e.ApprovedByTeacherId == teacherId);
    }

    public IQueryable<Enrollment> GetCourseListQueryable(int courseId)
    {
        return _context.Enrollments
            .AsNoTracking()
            .Include(e => e.Course!).ThenInclude(c => c.TeachingMode)
            .Include(e => e.Course!).ThenInclude(c => c.SessionType)
            .Include(e => e.Course!).ThenInclude(c => c.TeacherSubject).ThenInclude(ts => ts.Subject)
            .Include(e => e.LeaderStudent).ThenInclude(s => s!.User)
            .Include(e => e.Participants).ThenInclude(p => p.Student).ThenInclude(s => s.User)
            .Include(e => e.CourseSchedules).ThenInclude(cs => cs.Attendances)
            .Include(e => e.CourseSchedules).ThenInclude(cs => cs.TeacherAvailability).ThenInclude(ta => ta.TimeSlot)
            .Include(e => e.EnrollmentRequest)
            .Include(e => e.PricingSnapshot)
            .Include(e => e.OpenSessionRequest!).ThenInclude(r => r.Subject)
            .Include(e => e.OpenSessionRequest!).ThenInclude(r => r.TeachingMode)
            .Where(e => e.CourseId == courseId);
    }

    public async Task<Enrollment?> GetByIdForTeacherDetailAsync(int id, CancellationToken ct)
    {
        return await _context.Enrollments
            .AsNoTracking()
            .Include(e => e.Course!).ThenInclude(c => c.TeachingMode)
            .Include(e => e.Course!).ThenInclude(c => c.SessionType)
            .Include(e => e.Course!).ThenInclude(c => c.Sessions).ThenInclude(s => s.Units)
                .ThenInclude(u => u.ContentUnit)
            .Include(e => e.Course!).ThenInclude(c => c.Sessions).ThenInclude(s => s.Units)
                .ThenInclude(u => u.Lesson)
            .Include(e => e.Course!).ThenInclude(c => c.TeacherSubject).ThenInclude(ts => ts.Subject)
            .Include(e => e.LeaderStudent).ThenInclude(s => s!.User)
            .Include(e => e.Participants).ThenInclude(p => p.Student).ThenInclude(s => s.User)
            .Include(e => e.EnrollmentRequest!).ThenInclude(r => r.ProposedSessions)
            .Include(e => e.EnrollmentRequest!).ThenInclude(r => r.SelectedSessionSlots)
                .ThenInclude(ss => ss.Units).ThenInclude(u => u.ContentUnit)
            .Include(e => e.EnrollmentRequest!).ThenInclude(r => r.SelectedSessionSlots)
                .ThenInclude(ss => ss.Units).ThenInclude(u => u.Lesson)
            .Include(e => e.PricingSnapshot)
            .Include(e => e.OpenSessionRequest!).ThenInclude(r => r.Subject)
            .Include(e => e.OpenSessionRequest!).ThenInclude(r => r.TeachingMode)
            .Include(e => e.CourseSchedules)
                .ThenInclude(cs => cs.TeacherAvailability)
                    .ThenInclude(ta => ta.TimeSlot)
            .Include(e => e.CourseSchedules).ThenInclude(cs => cs.Attendances)
            .Include(e => e.CourseSchedules).ThenInclude(cs => cs.CourseSession)
                .ThenInclude(s => s!.Units).ThenInclude(u => u.ContentUnit)
            .Include(e => e.CourseSchedules).ThenInclude(cs => cs.CourseSession)
                .ThenInclude(s => s!.Units).ThenInclude(u => u.Lesson)
            .FirstOrDefaultAsync(e => e.Id == id, ct);
    }

    public Task<Enrollment?> GetByIdWithCourseAsync(int id, CancellationToken ct)
    {
        return _context.Enrollments
            .AsNoTracking()
            .Include(e => e.Course)
            .Include(e => e.Participants).ThenInclude(p => p.Student)
            .Include(e => e.LeaderStudent)
            .FirstOrDefaultAsync(e => e.Id == id, ct);
    }

    public Task<string?> GetSucceededInvoiceNumberAsync(int enrollmentId, CancellationToken ct)
    {
        return _context.EnrollmentPayments
            .AsNoTracking()
            .Where(ep => ep.EnrollmentParticipant.EnrollmentId == enrollmentId
                         && ep.Payment.Status == PaymentStatus.Succeeded
                         && ep.Payment.InvoiceNumber != null)
            .OrderByDescending(ep => ep.Payment.CreatedAt)
            .Select(ep => ep.Payment.InvoiceNumber)
            .FirstOrDefaultAsync(ct);
    }

    public Task<string?> GetSucceededPaymentProviderAsync(int enrollmentId, CancellationToken ct)
    {
        return _context.EnrollmentPayments
            .AsNoTracking()
            .Where(ep => ep.EnrollmentParticipant.EnrollmentId == enrollmentId
                         && ep.Payment.Status == PaymentStatus.Succeeded)
            .OrderByDescending(ep => ep.Payment.CreatedAt)
            .Select(ep => ep.Payment.PaymentProvider)
            .FirstOrDefaultAsync(ct);
    }

    public Task<bool> AnyActiveOrPendingPaymentAsync(
        IReadOnlyCollection<int> studentIds,
        CancellationToken cancellationToken = default)
    {
        if (studentIds == null || studentIds.Count == 0)
            return Task.FromResult(false);

        return _context.Enrollments
            .AsNoTracking()
            .AnyAsync(
                e => e.Participants.Any(p => studentIds.Contains(p.StudentId))
                     && (e.EnrollmentStatus == EnrollmentStatus.Active
                         || e.EnrollmentStatus == EnrollmentStatus.PendingPayment),
                cancellationToken);
    }
}
