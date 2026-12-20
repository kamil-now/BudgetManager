using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Models;
using BudgetManager.Application.Security;
using BudgetManager.Application.Validators;
using BudgetManager.Domain.Entities;

namespace BudgetManager.Application.Queries;

public record GetLedgerQuery(Guid Id) : IRequest<LedgerDTO>, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources => [Resource.Of<Ledger>(Id)];
}

public sealed class GetLedgerHandler(ILedgerReader ledgerReader) : IRequestHandler<GetLedgerQuery, LedgerDTO>
{
    public async Task<LedgerDTO> Handle(GetLedgerQuery query, CancellationToken cancellationToken)
        => await ledgerReader.ReadAsync(query.Id, cancellationToken)
            ?? throw new NotFoundException($"Ledger {query.Id} not found.");
}
