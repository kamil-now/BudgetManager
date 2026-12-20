using BudgetManager.Application.Models;

namespace BudgetManager.Application.Interfaces;

public interface ILedgerListReader
{
    Task<IReadOnlyList<LedgerListItemDTO>> ReadAllAsync(Guid ownerId, CancellationToken cancellationToken = default);
}
