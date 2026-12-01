using Qalam.Data.Entity.Identity;
using Qalam.Infrastructure.InfrastructureBases;

namespace Qalam.Infrastructure.Abstracts;

public interface IReviewerAccountRepository : IGenericRepositoryAsync<ReviewerAccount>
{
    /// <summary>
    /// Returns the ReviewerAccount for the user when IsActive=true; null otherwise.
    /// Used by the OTP verify and send paths to enable the production bypass for this user.
    /// </summary>
    Task<ReviewerAccount?> GetActiveByUserIdAsync(int userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the active ReviewerAccount for the user whose User.PhoneNumber matches
    /// <paramref name="fullPhoneNumber"/> (joins Users). Used by the send-OTP path
    /// before a User reference is on hand.
    /// </summary>
    Task<ReviewerAccount?> GetActiveByPhoneAsync(string fullPhoneNumber, CancellationToken cancellationToken = default);

    Task<ReviewerAccount?> GetByIdWithUserAsync(int id, CancellationToken cancellationToken = default);

    Task<List<ReviewerAccount>> ListWithUserAsync(CancellationToken cancellationToken = default);
}
