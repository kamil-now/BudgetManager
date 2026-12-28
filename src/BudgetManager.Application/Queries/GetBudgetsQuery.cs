using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Models;
using BudgetManager.Application.Security;

namespace BudgetManager.Application.Queries;

public record GetBudgetsQuery() : IRequest<IEnumerable<BudgetListItemDTO>>, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources => [];
}

public sealed class GetBudgetsHandler(IRepository repository)
    : IRequestHandler<GetBudgetsQuery, IEnumerable<BudgetListItemDTO>>
{
    public async Task<IEnumerable<BudgetListItemDTO>> Handle(GetBudgetsQuery query, CancellationToken cancellationToken)
        => await repository.GetCurrentUserBudgetsAsync(query, cancellationToken);
}
