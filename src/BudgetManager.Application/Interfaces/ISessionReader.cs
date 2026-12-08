namespace BudgetManager.Application.Interfaces;

public interface ISessionReader
{
    Task<Guid?> ReadUserIdAsync(string tokenHash, DateTimeOffset now, CancellationToken cancellationToken);
}
