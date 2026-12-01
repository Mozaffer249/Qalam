using Microsoft.EntityFrameworkCore;
using Qalam.Data.Entity.Identity;
using Qalam.Infrastructure.Abstracts;
using Qalam.Infrastructure.context;
using Qalam.Infrastructure.InfrastructureBases;

namespace Qalam.Infrastructure.Repositories;

public class ReviewerAccountRepository : GenericRepositoryAsync<ReviewerAccount>, IReviewerAccountRepository
{
    private readonly DbSet<ReviewerAccount> _set;

    public ReviewerAccountRepository(ApplicationDBContext context) : base(context)
    {
        _set = context.Set<ReviewerAccount>();
    }

    public Task<ReviewerAccount?> GetActiveByUserIdAsync(int userId, CancellationToken cancellationToken = default) =>
        _set.AsNoTracking()
            .FirstOrDefaultAsync(r => r.UserId == userId && r.IsActive, cancellationToken);

    public Task<ReviewerAccount?> GetActiveByPhoneAsync(string fullPhoneNumber, CancellationToken cancellationToken = default) =>
        _set.AsNoTracking()
            .Include(r => r.User)
            .FirstOrDefaultAsync(r => r.IsActive && r.User.PhoneNumber == fullPhoneNumber, cancellationToken);

    public Task<ReviewerAccount?> GetByIdWithUserAsync(int id, CancellationToken cancellationToken = default) =>
        _set.Include(r => r.User)
            .Include(r => r.CreatedByUser)
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

    public Task<List<ReviewerAccount>> ListWithUserAsync(CancellationToken cancellationToken = default) =>
        _set.AsNoTracking()
            .Include(r => r.User)
            .Include(r => r.CreatedByUser)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync(cancellationToken);
}
