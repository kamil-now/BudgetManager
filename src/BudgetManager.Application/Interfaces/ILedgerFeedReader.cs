using BudgetManager.Domain.Models;

namespace BudgetManager.Application.Interfaces;

public interface ILedgerFeedReader
{
    Task<LedgerFeed> ReadAsync(Guid ledgerId, LedgerFeedFilters filters, CancellationToken cancellationToken = default);
}
