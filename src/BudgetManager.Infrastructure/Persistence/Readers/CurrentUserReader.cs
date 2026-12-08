using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Models;
using Microsoft.EntityFrameworkCore;

namespace BudgetManager.Infrastructure.Persistence.Readers;

public sealed class CurrentUserReader(ApplicationDbContext dbContext) : ICurrentUserReader
{
    public async Task<CurrentUserDTO?> ReadAsync(Guid userId, CancellationToken cancellationToken)
        => await dbContext.Users
            .AsNoTracking()
            .Where(x => x.Id == userId)
            .Select(x => CurrentUserDTO.Of(x))
            .SingleOrDefaultAsync(cancellationToken);
}
