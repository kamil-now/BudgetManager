using BudgetManager.Application.Models;

namespace BudgetManager.Application.Interfaces;

public interface ILedgerStatisticsReader
{
    Task<LedgerStatisticsDTO?> ReadAsync(Guid ledgerId, LedgerStatisticsFiltersDTO filters, CancellationToken cancellationToken = default);
}
