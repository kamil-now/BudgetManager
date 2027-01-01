using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Models;
using BudgetManager.Application.Security;
using BudgetManager.Application.Validators;
using BudgetManager.Domain.Entities;

namespace BudgetManager.Application.Queries;

public record GetBudgetFeedQuery(Guid BudgetId, BudgetFeedFiltersDTO Filters) : IRequest<BudgetFeedDTO>, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources => [Resource.Of<Budget>(BudgetId)];
}

public sealed class GetBudgetFeedHandler(IRepository repository) : IRequestHandler<GetBudgetFeedQuery, BudgetFeedDTO>
{
    private const int MaxFeedLimit = 200;

    public async Task<BudgetFeedDTO> Handle(GetBudgetFeedQuery query, CancellationToken cancellationToken)
    {
        var filters = query.Filters;

        filters.EnsureValid();
        filters.Offset.EnsureNonnegative(nameof(filters.Offset));
        if (filters.Limit < 1 || filters.Limit > MaxFeedLimit)
        {
            throw new ValidationException($"Limit must be between 1 and {MaxFeedLimit}.");
        }

        return await repository.GetBudgetFeedAsync(query, cancellationToken);
    }
}
