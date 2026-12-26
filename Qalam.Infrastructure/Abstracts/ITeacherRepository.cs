using Qalam.Data.DTOs.Admin;
using Qalam.Data.DTOs.Student;
using Qalam.Data.DTOs.Teacher;
using Qalam.Data.Entity.Common.Enums;
using Qalam.Data.Entity.Teacher;
using Qalam.Data.Results;
using Qalam.Infrastructure.InfrastructureBases;
using StudentEntity = Qalam.Data.Entity.Student.Student;

namespace Qalam.Infrastructure.Abstracts;

public interface ITeacherRepository : IGenericRepositoryAsync<Teacher>
{
    Task<Teacher?> GetByUserIdAsync(int userId);
    Task<Teacher?> GetByIdWithLevelAsync(int teacherId, CancellationToken cancellationToken = default);
    Task UpdateStatusAsync(int teacherId, TeacherStatus status);
    Task UpdateLocationAsync(int teacherId, TeacherLocation location);

    // Admin operations
    IQueryable<Teacher> GetPendingTeachersQueryable();
    Task<int> CountAsync(IQueryable<Teacher> query);
    Task<List<PendingTeacherDto>> GetPendingTeachersDtoAsync(int pageNumber, int pageSize);
    Task<List<PendingVerificationTeacherSummaryDto>> GetPendingVerificationTeacherSummariesAsync(
        CancellationToken cancellationToken = default);
    Task<TeacherDetailsDto?> GetTeacherDetailsAsync(int teacherId);

    /// <summary>Set starter level on all teachers where <see cref="Teacher.TeacherLevelId"/> is null.</summary>
    Task<int> BackfillStarterLevelForTeachersWithoutLevelAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Admin paginated teacher browse with optional filters (status, location, subject, domain, dates, search).
    /// </summary>
    Task<PaginatedResult<AdminTeacherListItemDto>> SearchForAdminAsync(
        AdminTeacherListFilters filters,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// All matching teachers for CSV export (no pagination). Returns null when count exceeds <paramref name="maxRows"/>.
    /// </summary>
    Task<List<AdminTeacherListItemDto>?> ExportForAdminAsync(
        AdminTeacherListFilters filters,
        int maxRows,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Aggregate counts by <see cref="TeacherStatus"/> for admin status cards.
    /// When <paramref name="includeAwaitingPlatformLaunch"/> is true, also counts Active teachers
    /// who have subjects and active availability (held by the launch gate).
    /// </summary>
    Task<AdminTeacherStatusSummaryDto> GetStatusSummaryAsync(
        bool includeAwaitingPlatformLaunch,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Batch projection used by the targeting service after matching: returns (TeacherId, Email)
    /// pairs for the supplied teacher ids whose User.Email is non-empty. Single query, narrow SELECT.
    /// </summary>
    Task<List<(int TeacherId, string Email)>> GetEmailsByTeacherIdsAsync(IReadOnlyCollection<int> teacherIds, CancellationToken cancellationToken = default);

    /// <summary>
    /// Batch projection for OSR notifications: (TeacherId, Email, PhoneNumber) for the given ids.
    /// Email/Phone may be null/empty when missing on the linked user.
    /// </summary>
    Task<List<(int TeacherId, string? Email, string? PhoneNumber)>> GetContactInfoByTeacherIdsAsync(
        IReadOnlyCollection<int> teacherIds,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Batch projection for notification fan-out: TeacherId → linked UserId for the given ids.
    /// Teachers whose <see cref="Data.Entity.Teacher.Teacher.UserId"/> is null are omitted.
    /// </summary>
    Task<Dictionary<int, int>> GetUserIdsByTeacherIdsAsync(
        IReadOnlyCollection<int> teacherIds,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Student-facing recommendation: top <paramref name="take"/> teachers narrowed by the student's
    /// profile (DomainId / LevelId / GradeId, when present). Filters: Teacher.Status == Active and
    /// IsActive. Ordered by RatingAverage DESC, approved-reviews count DESC, CreatedAt DESC.
    /// Single SQL round-trip — projects straight to <see cref="TeacherCardDto"/>.
    /// </summary>
    Task<List<TeacherCardDto>> GetRecommendedForStudentAsync(
        StudentEntity student,
        int take,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Household recommendation: top teachers whose active subjects match any of the given domain ids.
    /// Empty <paramref name="domainIds"/> → unfiltered top-N active teachers.
    /// </summary>
    Task<List<TeacherCardDto>> GetRecommendedForDomainsAsync(
        IReadOnlyCollection<int> domainIds,
        int take,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Student-facing paginated browse with optional filters. Every filter is AND-combined when supplied.
    /// Used by the scenario-2 "Find a Teacher" picker before setting <c>TargetedTeacherId</c>.
    /// </summary>
    Task<PaginatedResult<TeacherCardDto>> SearchAsync(
        TeacherSearchFilters filters,
        CancellationToken cancellationToken = default);

    /// <summary>Student-facing profile with enrollment/course/subject stats and nested previews.</summary>
    /// <param name="limit">Max items for subjects/reviews/certificates/courses previews (clamped 1–20).</param>
    Task<StudentTeacherProfileDto?> GetStudentProfileAsync(
        int teacherId,
        int limit = 10,
        CancellationToken cancellationToken = default);

    /// <summary>Approved reviews for a teacher (paginated).</summary>
    Task<PaginatedResult<StudentTeacherReviewDto>> GetStudentReviewsAsync(
        int teacherId,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default);

    /// <summary>Approved certificate documents for a teacher (paginated).</summary>
    Task<PaginatedResult<StudentTeacherCertificateDto>> GetStudentCertificatesAsync(
        int teacherId,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default);

    /// <summary>Lightweight students/sessions counts for teacher self-profile.</summary>
    Task<(int StudentsCount, int SessionsCount)> GetMyProfileStatsAsync(
        int teacherId,
        CancellationToken cancellationToken = default);
}

/// <summary>Filter + paging + sort inputs for <see cref="ITeacherRepository.SearchAsync"/>.</summary>
public record TeacherSearchFilters(
    int? SubjectId,
    List<int>? SubjectIds,
    int? DomainId,
    int? CurriculumId,
    int? ParentSubjectId,
    int? LevelId,
    int? GradeId,
    int? QuranContentTypeId,
    List<int>? QuranContentTypeIds,
    int? QuranLevelId,
    List<int>? QuranLevelIds,
    List<int>? WritableFilterValueIds,
    List<FieldLevelPairFilter>? FieldLevelPairs,
    TeacherLocation? Location,
    decimal? MinRating,
    string? Search,
    TeacherSearchSort SortBy,
    int PageNumber,
    int PageSize);

public enum TeacherSearchSort
{
    Rating = 1,
    Newest = 2,
    NameAsc = 3
}

/// <summary>Filter + paging + sort inputs for <see cref="ITeacherRepository.SearchForAdminAsync"/>.</summary>
public record AdminTeacherListFilters(
    TeacherStatus? Status,
    TeacherLocation? Location,
    int? SubjectId,
    string? Search,
    AdminTeacherListSort SortBy,
    int PageNumber,
    int PageSize,
    int? DomainId = null,
    DateTime? CreatedFrom = null,
    DateTime? CreatedTo = null,
    string? RequirementCode = null,
    TeacherRequirementFilterStatus? RequirementStatus = null,
    bool? MissingTeacherLevel = null);

/// <summary>Submission/verification filter for a registration requirement code.</summary>
public enum TeacherRequirementFilterStatus
{
    Submitted = 1,
    NotSubmitted = 2,
    Pending = 3,
    Approved = 4,
    Rejected = 5
}

public enum AdminTeacherListSort
{
    Newest = 1,
    NameAsc = 2,
    Status = 3
}
