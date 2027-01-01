using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Models;
using BudgetManager.Application.Security;
using BudgetManager.Application.Validators;
using BudgetManager.Domain.Entities;

namespace BudgetManager.Application.Queries;

public record GetBudgetStatisticsQuery(Guid BudgetId, FeedItemFiltersDTO Filters) : IRequest<BudgetStatisticsDTO>, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources => [Resource.Of<Budget>(BudgetId)];
}

public sealed class GetBudgetStatisticsHandler(IRepository repository) : IRequestHandler<GetBudgetStatisticsQuery, BudgetStatisticsDTO>
{
    public async Task<BudgetStatisticsDTO> Handle(GetBudgetStatisticsQuery query, CancellationToken cancellationToken)
    {
        query.Filters.EnsureValid();

        return await repository.GetBudgetStatisticsAsync(query, cancellationToken);
    }
}
