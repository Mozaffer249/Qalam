using Qalam.Data.DTOs.Admin.ReviewerAccounts;
using Qalam.Data.Entity.Identity;
using Qalam.Service.Abstracts;

namespace Qalam.Service.Implementations;

public class ReviewerAccountProvider : IReviewerAccountProvider
{
    public ReviewerAccountAdminDto ToAdminDto(ReviewerAccount entity) =>
        new()
        {
            Id = entity.Id,
            UserId = entity.UserId,
            PhoneNumber = entity.User?.PhoneNumber,
            Email = entity.User?.Email,
            FullName = BuildFullName(entity.User),
            IsActive = entity.IsActive,
            Notes = entity.Notes,
            DomainId = entity.User?.StudentProfile?.DomainId,
            CurriculumId = entity.User?.StudentProfile?.CurriculumId,
            LevelId = entity.User?.StudentProfile?.LevelId,
            GradeId = entity.User?.StudentProfile?.GradeId,
            CreatedByUserId = entity.CreatedByUserId,
            CreatedByName = BuildFullName(entity.CreatedByUser),
            CreatedAt = entity.CreatedAt,
            UpdatedAt = entity.UpdatedAt,
        };

    private static string? BuildFullName(User? user)
    {
        if (user == null) return null;
        var full = $"{user.FirstName} {user.LastName}".Trim();
        return string.IsNullOrEmpty(full) ? null : full;
    }
}
