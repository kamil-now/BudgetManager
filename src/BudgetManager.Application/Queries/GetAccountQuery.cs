using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Models;
using BudgetManager.Application.Security;
using BudgetManager.Application.Validators;
using BudgetManager.Domain.Entities;

namespace BudgetManager.Application.Queries;

public record GetAccountQuery(Guid Id) : IRequest<AccountDTO>, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources => [Resource.Of<Account>(Id)];
}

public sealed class GetAccountHandler(IRepository accountReader) : IRequestHandler<GetAccountQuery, AccountDTO>
{
    public async Task<AccountDTO> Handle(GetAccountQuery query, CancellationToken cancellationToken)
        => await accountReader.GetAsync(query.Id, cancellationToken)
            ?? throw new NotFoundException($"Account {query.Id} not found.");
}
