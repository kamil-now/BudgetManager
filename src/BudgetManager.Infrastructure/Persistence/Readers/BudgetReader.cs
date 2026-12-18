using BudgetManager.Application.Interfaces;
using BudgetManager.Domain.Models;
using Microsoft.EntityFrameworkCore;

namespace BudgetManager.Infrastructure.Persistence.Readers;

public sealed class BudgetReader(ApplicationDbContext dbContext) : IBudgetReader
{
    public async Task<BudgetSummary?> ReadAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var budget = await dbContext.Budgets
            .AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new
            {
                x.Id,
                x.Name,
                Funds = x.Funds.OrderBy(f => f.Sequence).Select(f => new { f.Id, f.Name, f.IsArchived }).ToList()
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (budget is null)
        {
            return null;
        }

        var fundBalances = BalanceRows.ToBalances(await dbContext.FundMovements()
            .AsNoTracking()
            .Where(x => x.BudgetId == id)
            .GroupBy(x => new { x.FundId, x.Currency })
            .Select(g => new BalanceRow(g.Key.FundId, g.Key.Currency, g.Sum(x => x.Amount)))
            .ToArrayAsync(cancellationToken));

        return new BudgetSummary(
            budget.Id,
            budget.Name,
            [.. budget.Funds.Select(f => new BudgetSummary.Fund(f.Id, f.Name, BalanceRows.BalanceOf(fundBalances, f.Id), f.IsArchived))]);
    }
}
