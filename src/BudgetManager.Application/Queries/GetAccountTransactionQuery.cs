using BudgetManager.Application.Models;
using BudgetManager.Application.Security;
using BudgetManager.Application.Validators;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Interfaces;

namespace BudgetManager.Application.Queries;

public record GetAccountTransactionQuery(Guid AccountId, Guid Id) : IRequest<AccountTransactionDTO>, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources =>
        [Resource.Of<Account>(AccountId), Resource.Of<AccountTransaction>(Id)];
}


public sealed class GetAccountTransactionHandler(IRepository repository) : IRequestHandler<GetAccountTransactionQuery, AccountTransactionDTO>
{
    public async Task<AccountTransactionDTO> Handle(GetAccountTransactionQuery query, CancellationToken cancellationToken)
    {
        var transaction = (await store.GetAsync<AccountTransaction>(
            x => x.Id == query.Id && x.AccountId == query.AccountId && x.InTransfer == null && x.OutTransfer == null,
            cancellationToken)).SingleOrDefault()
            ?? throw new NotFoundException($"Transaction {query.Id} not found.");
        var allocation = (await store.GetAsync<Allocation>(x => x.IncomeId == query.Id, [x => x.Steps], cancellationToken)).SingleOrDefault();

        return new AccountTransactionDTO(
            transaction.Id,
            transaction.AccountId,
            transaction.Value,
            null,
            transaction.Date,
            null,
            transaction.Title,
            allocation is null ? [] : AllocationStepDTO.Of(allocation.Steps),
            transaction.FundId);
    }
}
