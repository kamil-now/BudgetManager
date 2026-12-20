using BudgetManager.Application.Models;

namespace BudgetManager.Application.Interfaces;

public interface ILedgerFeedReader
{
    Task<LedgerFeedPageDTO> ReadAsync(Guid ledgerId, LedgerFeedFiltersDTO filters, CancellationToken cancellationToken = default);
}
