namespace BudgetManager.Application.Interfaces;

public interface IExpiredDemoUserReader
{
    Task<IReadOnlyList<Guid>> ReadIdsAsync(DateTimeOffset createdAtOrBefore, int limit, CancellationToken cancellationToken = default);
}
