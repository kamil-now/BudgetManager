using BudgetManager.Application.Commands;
using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Interfaces;
using BudgetManager.Domain.Models;

namespace BudgetManager.Application.Handlers;

public sealed class CreateAllocationHandler(IEntityStore store, IUnallocatedReader unallocatedReader) : IRequestHandler<CreateAllocationCommand, Guid>
{
    public async Task<Guid> Handle(CreateAllocationCommand command, CancellationToken cancellationToken)
    {
        ValidateCommand(command);

        var amount = new Money(
            command.Amount ?? await unallocatedReader.ReadAsync(command.LedgerId, command.Currency, cancellationToken),
            command.Currency);
        var steps = await AllocationSteps.ResolveAsync(store, command.Allocation, amount, command.LedgerId, cancellationToken);

        var date = command.Date ?? new DateTimeOffset(DateTimeOffset.UtcNow.UtcDateTime.Date, TimeSpan.Zero);

        var allocation = Allocation.Create(command.LedgerId, amount, date, steps, command.Title);
        await AllocationSteps.EnsureValidAsync(store, allocation, cancellationToken);
        await store.CreateAsync(allocation, cancellationToken);

        await store.SaveChangesAsync(cancellationToken);

        return allocation.Id;
    }

    private static void ValidateCommand(CreateAllocationCommand command)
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
