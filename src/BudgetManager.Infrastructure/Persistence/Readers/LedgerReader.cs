using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Models;
using BudgetManager.Domain.Models;
using Microsoft.EntityFrameworkCore;

namespace BudgetManager.Infrastructure.Persistence.Readers;

public sealed class LedgerReader(ApplicationDbContext dbContext) : ILedgerReader
{
    public async Task<LedgerDTO?> ReadAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var ledger = await dbContext.Ledgers
            .AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new
            {
                x.Id,
                x.Name,
                Accounts = x.Accounts
                    .OrderBy(a => a.Sequence)
                    .ThenBy(a => a.Name)
                    .Select(a => new { a.Id, a.Name, a.IsArchived })
                    .ToList(),
                Budgets = x.Budgets
                    .OrderBy(b => b.Sequence)
                    .ThenBy(b => b.Name)
                    .Select(b => new
                    {
                        b.Id,
                        b.Name,
                        Funds = b.Funds.OrderBy(f => f.Sequence).Select(f => new { f.Id, f.Name, f.IsArchived, HasAllocations = dbContext.AllocationSteps.Any(s => s.FundId == f.Id) }).ToList()
                    })
                    .ToList()
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (ledger is null)
        {
            return null;
        }

        var accountBalances = BalanceRows.ToBalances(await dbContext.AccountTransactions
            .AsNoTracking()
            .Where(x => x.Account.LedgerId == id)
            .GroupBy(x => new { x.AccountId, x.Value.Currency })
            .Select(g => new BalanceRow(g.Key.AccountId, g.Key.Currency, g.Sum(x => x.Value.Amount)))
            .ToArrayAsync(cancellationToken));

        var fundBalances = BalanceRows.ToBalances(await FundMovement.Create(dbContext)
            .AsNoTracking()
            .Where(x => x.LedgerId == id)
            .GroupBy(x => new { x.FundId, x.Currency })
            .Select(g => new BalanceRow(g.Key.FundId, g.Key.Currency, g.Sum(x => x.Amount)))
            .ToArrayAsync(cancellationToken));

        var accounts = ledger.Accounts
            .Select(a => new AccountDTO
            {
                Id = a.Id,
                Balance = BalanceRows.BalanceOf(accountBalances, a.Id),
                Name = a.Name,
                IsArchived = a.IsArchived
            })
            .ToArray();

        var budgets = ledger.Budgets
            .Select(b => BalanceRows.ToBudget(b.Id, b.Name, b.Funds.Select(f => (f.Id, f.Name, f.IsArchived, f.HasAllocations)), fundBalances))
            .ToArray();

        return new LedgerDTO
        {
            Id = ledger.Id,
            Name = ledger.Name,
            Accounts = accounts,
            Budgets = budgets,
            Balance = Balance.Sum(accounts.Select(x => x.Balance))
        };
    }
}
