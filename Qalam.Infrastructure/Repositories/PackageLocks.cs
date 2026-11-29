using Microsoft.EntityFrameworkCore;
using Qalam.Infrastructure.context;

namespace Qalam.Infrastructure.Repositories;

public static class PackageLocks
{
    public static async Task AcquireAsync(ApplicationDBContext db, string resource, CancellationToken ct)
    {
        if (!db.Database.IsSqlServer())
            return;

        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
             DECLARE @result int;
             EXEC @result = sp_getapplock @Resource = {resource}, @LockMode = 'Exclusive',
                 @LockOwner = 'Transaction', @LockTimeout = 30000;
             IF @result < 0 THROW 50001, 'Could not acquire checkout lock.', 1;
             """, ct);
    }
}
