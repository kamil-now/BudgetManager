namespace BudgetManager.Application.Interfaces;

public interface IRegistrationAllowlist
{
    Task<bool> IsAllowedAsync(string email, CancellationToken cancellationToken);
}
