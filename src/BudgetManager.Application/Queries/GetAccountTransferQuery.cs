using BudgetManager.Application.Models;
using BudgetManager.Application.Security;
using BudgetManager.Application.Validators;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Interfaces;

namespace BudgetManager.Application.Queries;

public record GetAccountTransferQuery(Guid AccountId, Guid Id) : IRequest<AccountTransactionDTO>, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources =>
        [Resource.Of<AccountTransfer>(Id), Resource.Of<Account>(AccountId)];
}

public sealed class GetAccountTransferHandler(IRepository repository) : IRequestHandler<GetAccountTransferQuery, AccountTransactionDTO>
{
    public async Task<AccountTransactionDTO> Handle(GetAccountTransferQuery query, CancellationToken cancellationToken)
    {
        var transfer = (await store.GetAsync<AccountTransfer>(
            x => x.Id == query.Id && (x.Expense.AccountId == query.AccountId || x.Income.AccountId == query.AccountId),
            [x => x.Expense, x => x.Income],
            cancellationToken)).SingleOrDefault()
            ?? throw new NotFoundException($"Transfer {query.Id} not found.");

        return new AccountTransactionDTO(
            transfer.Id,
            transfer.Expense.AccountId,
            -transfer.Expense.Value,
            transfer.IsExchange ? transfer.Income.Value : null,
            transfer.Income.Date,
            transfer.Income.AccountId,
            transfer.Income.Title,
            []);
    }
}
