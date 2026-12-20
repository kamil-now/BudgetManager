using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Models;
using Microsoft.EntityFrameworkCore;

namespace BudgetManager.Infrastructure.Persistence.Readers;

public sealed class BudgetReader(ApplicationDbContext dbContext) : IBudgetReader
{
    public async Task<BudgetDTO?> ReadAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var budget = await dbContext.Budgets
            .AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new
            {
                x.Id,
                x.Name,
                Funds = x.Funds.OrderBy(f => f.Sequence).Select(f => new { f.Id, f.Name, f.IsArchived, HasAllocations = dbContext.AllocationSteps.Any(s => s.FundId == f.Id) }).ToList()
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (budget is null)
        {
            return null;
        }

        var fundBalances = BalanceRows.ToBalances(await FundMovement.Create(dbContext)
            .AsNoTracking()
            .Where(x => x.BudgetId == id)
            .GroupBy(x => new { x.FundId, x.Currency })
            .Select(g => new BalanceRow(g.Key.FundId, g.Key.Currency, g.Sum(x => x.Amount)))
            .ToArrayAsync(cancellationToken));

        return BalanceRows.ToBudget(budget.Id, budget.Name, budget.Funds.Select(f => (f.Id, f.Name, f.IsArchived, f.HasAllocations)), fundBalances);
    }
}
