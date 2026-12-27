using Qalam.Data.Entity.Course;
using Qalam.Infrastructure.InfrastructureBases;

namespace Qalam.Infrastructure.Abstracts;

public interface ICourseRepository : IGenericRepositoryAsync<Course>
{
    /// <summary>
    /// Gets a course by ID with all navigation properties loaded (Domain, Subject, Teacher, etc.)
    /// </summary>
    Task<Course?> GetByIdWithDetailsAsync(int courseId);
    
    /// <summary>
    /// Checks if a course has any enrollments (active or completed)
    /// </summary>
    Task<bool> HasEnrollmentsAsync(int courseId);
    Task<bool> HasPackageAssignmentsAsync(int courseId, CancellationToken ct);
    Task AcquireTeacherBookingLockAsync(int teacherId, CancellationToken ct);
    
    /// <summary>
    /// Gets courses for a specific teacher with filtering and pagination
    /// </summary>
    IQueryable<Course> GetTeacherCoursesQueryable(int teacherId);

    /// <summary>
    /// Gets published, active courses for student catalog (Status == Published, IsActive == true).
    /// </summary>
    IQueryable<Course> GetPublishedCoursesQueryable();

    /// <summary>
    /// Loads an open group course's canonical cohort sessions (ordered by SessionNumber).
    /// </summary>
    Task<List<CourseGroupSession>> GetGroupSessionsAsync(int courseId, CancellationToken ct = default);

    /// <summary>
    /// Counts enrollments for an open group course by payment state.
    /// Paid = Active or Completed; Pending = PendingPayment.
    /// </summary>
    Task<(int Paid, int Pending)> GetOpenGroupEnrollmentCountsAsync(int courseId, CancellationToken ct = default);
}
