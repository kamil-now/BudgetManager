using BudgetManager.Application.Commands;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Interfaces;
using BudgetManager.Domain.Models;

namespace BudgetManager.Application.Handlers;

public sealed class UpdateAllocationHandler(IEntityStore store) : IRequestHandler<UpdateAllocationCommand>
{
    public async Task Handle(UpdateAllocationCommand command, CancellationToken cancellationToken)
    {
        ValidateCommand(command);

        var allocation = await store.GetAsync<Allocation>(command.Id, [x => x.Transactions], cancellationToken);
        if (allocation.LedgerId != command.LedgerId)
        {
            throw new NotFoundException($"Allocation {command.Id} not found.");
        }

        if (allocation.IsInitial && command.Date != allocation.Date)
        {
            throw new ValidationException("Initial allocation date cannot be changed.");
        }

        var amount = new Money(command.Amount, command.Currency);
        var amounts = await IncomeAllocation.SplitAsync(store, command.Allocation, amount, command.LedgerId, cancellationToken);
        if (amounts.Count == 0)
        {
            throw new ValidationException("Allocation does not allocate anything to funds.");
        }

        foreach (var transaction in allocation.Transactions)
        {
            await store.DeleteAsync<FundTransaction>(transaction.Id, cancellationToken);
        }

        allocation.Update(command.Currency, command.Date, command.Title);
        foreach (var fundAmount in amounts)
        {
            await store.CreateAsync(
                FundTransaction.Allocate(fundAmount.FundId, new Money(fundAmount.Amount, command.Currency), allocation),
                cancellationToken);
        }

        await store.SaveChangesAsync(cancellationToken);
    }

    private static void ValidateCommand(UpdateAllocationCommand command)
    {
        command.Currency.EnsureValidCurrency();

        if (command.Allocation is null)
        {
            throw new ValidationException("Allocation cannot be empty.");
        }

        command.Allocation.EnsureValidFundAllocation(command.Amount);
        command.Title?.EnsureNotLongerThan(Constants.MaxTitleLength);
    }
}
