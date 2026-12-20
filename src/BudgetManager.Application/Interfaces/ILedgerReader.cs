using BudgetManager.Application.Models;

namespace BudgetManager.Application.Interfaces;

public interface ILedgerReader
{
    Task<LedgerDTO?> ReadAsync(Guid id, CancellationToken cancellationToken = default);
}
