using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Models;
using BudgetManager.Application.Security;

namespace BudgetManager.Application.Queries;

public record GetLedgersQuery() : IRequest<IEnumerable<LedgerListItemDTO>>, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources => [];
}

public sealed class GetLedgersHandler(IRepository repository)
    : IRequestHandler<GetLedgersQuery, IEnumerable<LedgerListItemDTO>>
{
    public async Task<IEnumerable<LedgerListItemDTO>> Handle(GetLedgersQuery query, CancellationToken cancellationToken)
        => await repository.GetCurrentUserLedgersAsync(query, cancellationToken);
}
