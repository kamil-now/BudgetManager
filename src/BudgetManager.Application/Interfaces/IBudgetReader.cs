using BudgetManager.Application.Models;

namespace BudgetManager.Application.Interfaces;

public interface IBudgetReader
{
    Task<BudgetDTO?> ReadAsync(Guid id, CancellationToken cancellationToken = default);
}
