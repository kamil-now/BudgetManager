using BudgetManager.Application.Models;

namespace BudgetManager.Application.Interfaces;

public interface ICurrentUserReader
{
    Task<CurrentUserDTO?> ReadAsync(Guid userId, CancellationToken cancellationToken);
}
