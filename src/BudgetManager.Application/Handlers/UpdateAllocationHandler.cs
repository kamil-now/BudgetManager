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

        var allocation = await store.GetAsync<Allocation>(command.Id, [x => x.Steps, x => x.Transactions], cancellationToken);
        if (allocation.LedgerId != command.LedgerId)
        {
            throw new NotFoundException($"Allocation {command.Id} not found.");
        }

        if (allocation.IncomeId is not null)
        {
            throw new ValidationException("Allocation of an income can only be changed through the income.");
        }

        if (allocation.IsInitial && command.Date != allocation.Date)
        {
            throw new ValidationException("Initial allocation date cannot be changed.");
        }

        var amount = new Money(command.Amount, command.Currency);
        var steps = await AllocationSteps.ResolveAsync(store, command.Allocation, amount, command.LedgerId, cancellationToken);

        allocation.Update(command.Currency, command.Date, command.Title);
        allocation.Split(steps, command.Amount);
        await AllocationSteps.EnsureValidAsync(store, allocation, cancellationToken);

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
