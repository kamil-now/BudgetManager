using BudgetManager.Application.Interfaces;
using BudgetManager.Domain.Models;
using Microsoft.EntityFrameworkCore;

namespace BudgetManager.Infrastructure.Persistence.Readers;

public sealed class AccountTransactionReader(ApplicationDbContext dbContext) : IAccountTransactionReader
{
    public async Task<AccountTransactionDetails?> ReadAsync(Guid accountId, Guid id, CancellationToken cancellationToken = default)
    {
        var transaction = await dbContext.AccountTransactions
            .AsNoTracking()
            .Where(x => x.Id == id
                && x.AccountId == accountId
                && x.InTransfer == null
                && x.OutTransfer == null)
            .Select(x => new AccountTransactionDetails(
                x.Id,
                x.AccountId,
                x.Account.Name,
                x.Value,
                x.Date,
                x.Title,
                Array.Empty<FundAmount>(),
                x.FundId))
            .SingleOrDefaultAsync(cancellationToken);

        if (transaction is null)
        {
            return null;
        }

        var allocations = await dbContext.FundTransactions
            .AsNoTracking()
            .Where(x => x.Allocation.IncomeId == id)
            .OrderBy(x => x.CreatedAt)
            .ThenBy(x => x.Id)
            .Select(x => new FundAmount(x.FundId, x.Value.Amount))
            .ToArrayAsync(cancellationToken);

        return transaction with { Allocations = allocations };
    }
}
