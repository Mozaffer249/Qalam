using Qalam.Data.DTOs.Admin.ReviewerAccounts;
using Qalam.Data.Entity.Identity;

namespace Qalam.Service.Abstracts;

public interface IReviewerAccountProvider
{
    ReviewerAccountAdminDto ToAdminDto(ReviewerAccount entity);
}
