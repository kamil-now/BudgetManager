using BudgetManager.Application.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace BudgetManager.Infrastructure.Persistence.Readers;

public sealed class SessionReader(ApplicationDbContext dbContext) : ISessionReader
{
    public async Task<Guid?> ReadUserIdAsync(string tokenHash, DateTimeOffset now, CancellationToken cancellationToken)
        => await dbContext.Sessions
            .AsNoTracking()
            .Where(x => x.TokenHash == tokenHash && x.ExpiresAt > now)
            .Select(x => (Guid?)x.UserId)
            .SingleOrDefaultAsync(cancellationToken);
}
