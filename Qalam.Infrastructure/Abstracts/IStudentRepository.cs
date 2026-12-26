using Qalam.Data.DTOs.Admin;
using Qalam.Data.Entity.Common.Enums;
using Qalam.Data.Entity.Student;
using Qalam.Data.Results;
using Qalam.Infrastructure.InfrastructureBases;

namespace Qalam.Infrastructure.Abstracts;

public interface IStudentRepository : IGenericRepositoryAsync<Student>
{
    Task<Student?> GetByUserIdAsync(int userId);
    Task<List<Student>> GetChildrenByGuardianIdAsync(int guardianId);
    Task<bool> IsIdentityNumberUniqueAsync(IdentityType type, string number, string? issuingCountryCode, int? excludeStudentId = null);

    /// <summary>
    /// Returns the set of notification-recipient UserIds for the given student ids: the guardian's
    /// user id when the student is a minor with a guardian, otherwise the student's own user id.
    /// Deduplicated; missing links are silently skipped.
    /// </summary>
    Task<List<int>> GetOwnerUserIdsForStudentsAsync(
        IReadOnlyCollection<int> studentIds,
        CancellationToken cancellationToken = default);

    Task<PaginatedResult<AdminStudentListItemDto>> SearchForAdminAsync(
        AdminStudentListFilters filters,
        CancellationToken cancellationToken = default);

    Task<AdminStudentDetailDto?> GetAdminDetailAsync(
        int studentId,
        CancellationToken cancellationToken = default);
}

/// <summary>Filter + paging inputs for <see cref="IStudentRepository.SearchForAdminAsync"/>.</summary>
public record AdminStudentListFilters(
    string? Search,
    bool? IsMinor,
    bool? IsActive,
    int PageNumber,
    int PageSize);
