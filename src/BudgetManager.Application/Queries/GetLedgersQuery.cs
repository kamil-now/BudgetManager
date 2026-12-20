using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Models;
using BudgetManager.Application.Security;
using BudgetManager.Application.Services;

namespace BudgetManager.Application.Queries;

public record GetLedgersQuery() : IRequest<IReadOnlyList<LedgerListItemDTO>>, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources => [];
}

public sealed class GetLedgersHandler(ICurrentUserService currentUser, ILedgerListReader ledgerListReader)
    : IRequestHandler<GetLedgersQuery, IReadOnlyList<LedgerListItemDTO>>
{
    public async Task<IReadOnlyList<LedgerListItemDTO>> Handle(GetLedgersQuery query, CancellationToken cancellationToken)
        => await ledgerListReader.ReadAllAsync(currentUser.UserId, cancellationToken);
}
