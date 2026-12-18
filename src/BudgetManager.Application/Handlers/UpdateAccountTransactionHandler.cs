using BudgetManager.Application.Commands;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Interfaces;
using BudgetManager.Domain.Models;

namespace BudgetManager.Application.Handlers;

public sealed class UpdateAccountTransactionHandler(IEntityStore store) : IRequestHandler<UpdateAccountTransactionCommand>
{
    public async Task Handle(UpdateAccountTransactionCommand command, CancellationToken cancellationToken)
    {
        ValidateCommand(command);

        var transaction = await store.GetAsync<AccountTransaction>(command.Id, cancellationToken);

        if (await store.ExistsAsync<AccountTransfer>(x => x.IncomeId == transaction.Id || x.ExpenseId == transaction.Id, cancellationToken))
        {
            throw new ValidationException("Transaction is part of a transfer and can only be changed through the transfer.");
        }

        if (transaction.AccountId != command.AccountId)
        {
            if (transaction.IsInitial)
            {
                throw new ValidationException("Initial balance cannot be moved to another account.");
            }

            var currentAccount = await store.GetAsync<Account>(transaction.AccountId, cancellationToken);
            var targetAccount = await store.GetAsync<Account>(command.AccountId, cancellationToken);

            if (currentAccount.LedgerId != targetAccount.LedgerId)
            {
                throw new ValidationException("Transaction target account must belong to the same ledger as the current account.");
            }
        }

        if (command.Amount.Amount > 0 && (command.AccountId != transaction.AccountId || command.Amount != transaction.Value))
        {
            await store.EnsureAccountNotArchivedAsync(command.AccountId, cancellationToken);
        }

        if (transaction.IsInitial)
        {
            if (command.Date != transaction.Date)
            {
                throw new ValidationException("Initial balance date cannot be changed.");
            }
            if (command.FundId is not null)
            {
                throw new ValidationException("Initial balance cannot be paid from a fund.");
            }
        }

        var existing = (await store.GetAsync<Allocation>(x => x.IncomeId == transaction.Id, cancellationToken)).SingleOrDefault();
        if (existing is not null)
        {
            existing = await store.GetAsync<Allocation>(existing.Id, [x => x.Transactions], cancellationToken);
        }
        var account = await store.GetAsync<Account>(command.AccountId, cancellationToken);
        var steps = await StepsAsync(command, transaction, existing, account.LedgerId, cancellationToken);

        if (command.FundId is { } fundId)
        {
            await ExpenseFund.EnsureInLedgerAsync(store, fundId, account.LedgerId, cancellationToken);
        }

        transaction.Update(command.AccountId, command.Amount, command.Date, command.Title, command.FundId);

        if (steps is null)
        {
            existing?.Update(existing.Currency, transaction.Date, existing.Title);
        }
        else
        {
            if (existing is not null)
            {
                await store.DeleteAsync<Allocation>(existing.Id, cancellationToken);
            }
            if (steps.Count > 0)
            {
                var allocation = Allocation.CreateForIncome(account.LedgerId, transaction, steps);
                await AllocationSteps.EnsureValidAsync(store, allocation, cancellationToken);
                await store.CreateAsync(allocation, cancellationToken);
            }
        }

        await store.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// The new allocation steps of the income: null keeps the existing allocation, empty removes it.
    /// </summary>
    private async Task<IReadOnlyList<AllocationRule>?> StepsAsync(
        UpdateAccountTransactionCommand command,
        AccountTransaction transaction,
        Allocation? existing,
        Guid ledgerId,
        CancellationToken cancellationToken)
    {
        if (command.Allocation is null)
        {
            if (existing is not null
                && (existing.Currency != command.Amount.Currency
                    || command.Amount.Amount <= 0
                    || command.Amount.Amount < existing.Total))
            {
                throw new ValidationException("Transaction has fund allocations; send a new allocation.");
            }
            return null;
        }

        if (!command.Allocation.AllocatesAnything)
        {
            return [];
        }

        if (transaction.IsInitial)
        {
            throw new ValidationException("Initial balance cannot be allocated to funds.");
        }

        return await AllocationSteps.ResolveAsync(store, command.Allocation, command.Amount, ledgerId, cancellationToken);
    }

    private static void ValidateCommand(UpdateAccountTransactionCommand command)
    {
        command.Amount.EnsureValid();
        command.Title?.EnsureNotLongerThan(Constants.MaxTitleLength);
        command.FundId.EnsureValidExpenseFund(command.Amount, command.Allocation);
        command.Allocation?.EnsureValidAllocation(command.Amount, allowClear: true);
    }
}
