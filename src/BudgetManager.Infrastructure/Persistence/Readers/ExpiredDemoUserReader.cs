using BudgetManager.Application.Interfaces;
using BudgetManager.Domain;
using Microsoft.EntityFrameworkCore;

namespace BudgetManager.Infrastructure.Persistence.Readers;

public sealed class ExpiredDemoUserReader(ApplicationDbContext dbContext) : IExpiredDemoUserReader
{
    public async Task<IReadOnlyList<Guid>> ReadIdsAsync(DateTimeOffset createdAtOrBefore, int limit, CancellationToken cancellationToken = default)
        => await dbContext.Users
            .AsNoTracking()
            .Where(x => x.Email.EndsWith(Constants.DemoEmailSuffix) && x.CreatedAt <= createdAtOrBefore)
            .OrderBy(x => x.CreatedAt)
            .Select(x => x.Id)
            .Take(limit)
            .ToListAsync(cancellationToken);
}
