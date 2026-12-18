using BudgetManager.Application.Commands;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Interfaces;
using BudgetManager.Domain.Models;

namespace BudgetManager.Application.Handlers;

public sealed class CreateAccountTransactionHandler(IEntityStore store) : IRequestHandler<CreateAccountTransactionCommand, Guid>
{
    public async Task<Guid> Handle(CreateAccountTransactionCommand command, CancellationToken cancellationToken)
    {
        ValidateCommand(command);

        if (command.Value.Amount > 0)
        {
            await store.EnsureAccountNotArchivedAsync(command.AccountId, cancellationToken);
        }

        IReadOnlyList<AllocationRule>? steps = null;
        var ledgerId = Guid.Empty;
        if (command.Allocation is not null || command.FundId is not null)
        {
            var account = await store.GetAsync<Account>(command.AccountId, cancellationToken);
            ledgerId = account.LedgerId;
            if (command.Allocation is not null)
            {
                steps = await AllocationSteps.ResolveAsync(store, command.Allocation, command.Value, account.LedgerId, cancellationToken);
            }
            if (command.FundId is { } fundId)
            {
                await ExpenseFund.EnsureInLedgerAsync(store, fundId, account.LedgerId, cancellationToken);
            }
        }

        var entity = await store.CreateAsync(
            AccountTransaction.Create(command.AccountId, command.Value, command.Date, command.Title, command.FundId),
            cancellationToken) ?? throw new InvalidOperationException("Failed to create AccountOperation.");

        if (steps is not null)
        {
            var allocation = Allocation.CreateForIncome(ledgerId, entity, steps);
            await AllocationSteps.EnsureValidAsync(store, allocation, cancellationToken);
            await store.CreateAsync(allocation, cancellationToken);
        }

        await store.SaveChangesAsync(cancellationToken);

        if (entity.Id == Guid.Empty)
        {
            throw new InvalidOperationException("AccountOperation ID cannot be empty.");
        }
        return entity.Id;
    }

    private static void ValidateCommand(CreateAccountTransactionCommand command)
    {
        command.Value.EnsureValid();
        command.Title?.EnsureNotLongerThan(Constants.MaxTitleLength);
        command.FundId.EnsureValidExpenseFund(command.Value, command.Allocation);
        command.Allocation?.EnsureValidAllocation(command.Value);
    }
}
