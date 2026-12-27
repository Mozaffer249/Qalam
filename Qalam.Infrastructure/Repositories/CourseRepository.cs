using Microsoft.EntityFrameworkCore;
using Qalam.Data.Entity.Common.Enums;
using Qalam.Data.Entity.Course;
using Qalam.Infrastructure.Abstracts;
using Qalam.Infrastructure.context;
using Qalam.Infrastructure.InfrastructureBases;

namespace Qalam.Infrastructure.Repositories;

public class CourseRepository : GenericRepositoryAsync<Course>, ICourseRepository
{
    private readonly DbSet<Course> _courses;
    private readonly ApplicationDBContext _context;

    public CourseRepository(ApplicationDBContext context) : base(context)
    {
        _courses = context.Set<Course>();
        _context = context;
    }

    public async Task<Course?> GetByIdWithDetailsAsync(int courseId)
    {
        return await _courses
            .Include(c => c.TeacherSubject)
                .ThenInclude(ts => ts.Subject)
                    .ThenInclude(s => s.Domain)
            .Include(c => c.TeacherSubject.Subject.Curriculum)
            .Include(c => c.TeacherSubject.Subject.Level)
            .Include(c => c.TeacherSubject.Subject.Grade)
            .Include(c => c.TeacherSubject.TeacherSubjectUnits)
                .ThenInclude(tsu => tsu.Unit)
            .Include(c => c.TeacherSubject.QuranContentTypes)
            .Include(c => c.TeacherSubject.QuranLevels)
            .Include(c => c.TeachingMode)
            .Include(c => c.SessionType)
            .Include(c => c.Teacher)
                .ThenInclude(t => t.User)
            .Include(c => c.Enrollments.Where(e =>
                e.EnrollmentStatus == EnrollmentStatus.Active
                || e.EnrollmentStatus == EnrollmentStatus.Completed))
            .Include(c => c.Sessions)
                .ThenInclude(s => s.Units)
                    .ThenInclude(u => u.ContentUnit)
            .Include(c => c.Sessions)
                .ThenInclude(s => s.Units)
                    .ThenInclude(u => u.Lesson)
            .Include(c => c.Sessions)
                .ThenInclude(s => s.QuranContentType)
            .Include(c => c.Sessions)
                .ThenInclude(s => s.QuranLevel)
            .FirstOrDefaultAsync(c => c.Id == courseId);
    }

    public Task AcquireTeacherBookingLockAsync(int teacherId, CancellationToken ct)
        => PackageLocks.AcquireAsync(_context, $"teacher-booking:{teacherId}", ct);

    public async Task<bool> HasPackageAssignmentsAsync(int courseId, CancellationToken ct)
        => await _context.EducationPackageItems.AnyAsync(x => x.CourseId == courseId, ct)
            || await _context.Enrollments.AnyAsync(x => x.CourseId == courseId && x.PackageSubscriptionId.HasValue, ct);

    public async Task<bool> HasEnrollmentsAsync(int courseId)
    {
        return await _context.Set<Enrollment>()
            .AnyAsync(e => e.CourseId == courseId &&
                          (e.EnrollmentStatus == EnrollmentStatus.Active ||
                           e.EnrollmentStatus == EnrollmentStatus.Completed
                           || (e.PackageSubscriptionId.HasValue && e.EnrollmentStatus == EnrollmentStatus.PendingPayment)));
    }

    public IQueryable<Course> GetTeacherCoursesQueryable(int teacherId)
    {
        return _courses
            .Include(c => c.TeacherSubject)
                .ThenInclude(ts => ts.Subject)
                    .ThenInclude(s => s.Domain)
            .Include(c => c.TeacherSubject.Subject.Curriculum)
            .Include(c => c.TeacherSubject.Subject.Level)
            .Include(c => c.TeacherSubject.Subject.Grade)
            .Include(c => c.TeachingMode)
            .Include(c => c.SessionType)
            .Include(c => c.Sessions)
            .Include(c => c.Enrollments.Where(e =>
                e.EnrollmentStatus == EnrollmentStatus.Active
                || e.EnrollmentStatus == EnrollmentStatus.Completed))
            .Where(c => c.TeacherId == teacherId)
            .OrderByDescending(c => c.CreatedAt);
    }

    public IQueryable<Course> GetPublishedCoursesQueryable()
    {
        return _courses
            .AsNoTracking()
            .Where(c => c.Status == CourseStatus.Published && c.IsActive)
            .Include(c => c.TeacherSubject)
                .ThenInclude(ts => ts.Subject)
                    .ThenInclude(s => s.Domain)
            .Include(c => c.TeacherSubject.Subject.Curriculum)
            .Include(c => c.TeacherSubject.Subject.Level)
            .Include(c => c.TeacherSubject.Subject.Grade)
            .Include(c => c.TeachingMode)
            .Include(c => c.SessionType)
            .Include(c => c.Teacher)
                .ThenInclude(t => t.User)
            .Include(c => c.Enrollments.Where(e => e.EnrollmentStatus == EnrollmentStatus.Active))
            .Include(c => c.Sessions)
            .OrderByDescending(c => c.CreatedAt);
    }

    public async Task<List<CourseGroupSession>> GetGroupSessionsAsync(int courseId, CancellationToken ct = default)
    {
        return await _context.CourseGroupSessions
            .AsNoTracking()
            .Where(gs => gs.CourseId == courseId)
            .OrderBy(gs => gs.SessionNumber)
            .ToListAsync(ct);
    }

    public async Task<(int Paid, int Pending)> GetOpenGroupEnrollmentCountsAsync(int courseId, CancellationToken ct = default)
    {
        var rows = await _context.Enrollments.AsNoTracking()
            .Where(e => e.CourseId == courseId && e.Kind == EnrollmentKind.OpenGroup
                        && e.EnrollmentStatus != EnrollmentStatus.Cancelled)
            .GroupBy(e => e.EnrollmentStatus)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        var paid = rows.Where(r => r.Status == EnrollmentStatus.Active || r.Status == EnrollmentStatus.Completed)
            .Sum(r => r.Count);
        var pending = rows.Where(r => r.Status == EnrollmentStatus.PendingPayment).Sum(r => r.Count);
        return (paid, pending);
    }
}
