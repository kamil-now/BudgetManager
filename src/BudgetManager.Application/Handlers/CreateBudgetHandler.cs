using BudgetManager.Application.Commands;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Interfaces;

namespace BudgetManager.Application.Handlers;

public sealed class CreateBudgetHandler(IEntityStore store) : IRequestHandler<CreateBudgetCommand, Guid>
{
    public async Task<Guid> Handle(CreateBudgetCommand command, CancellationToken cancellationToken)
    {
        await ValidateCommandAsync(command, cancellationToken);

        var sequences = (await store.GetAsync<Budget>(x => x.LedgerId == command.LedgerId, cancellationToken)).Select(x => x.Sequence);
        var budget = new Budget
        {
            LedgerId = command.LedgerId,
            Name = command.Name,
            Sequence = sequences.DefaultIfEmpty(-1).Max() + 1
        };
        budget.AddFunds(command.Funds);

        var entity = await store.CreateAsync(budget, cancellationToken) ?? throw new InvalidOperationException("Failed to create budget.");

        await store.SaveChangesAsync(cancellationToken);

        if (entity.Id == Guid.Empty)
        {
            throw new InvalidOperationException("Budget ID cannot be empty.");
        }
        return entity.Id;
    }

    private async Task ValidateCommandAsync(CreateBudgetCommand command, CancellationToken cancellationToken)
    {
        command.LedgerId.EnsureNotEmpty();
        command.Name.EnsureNotEmpty("Budget name").EnsureNotLongerThan(Constants.MaxNameLength, "Budget name");
        command.Funds.EnsureNotEmpty().EnsureValidFunds();

        if (await store.ExistsAsync<Budget>(x => x.Name == command.Name && x.LedgerId == command.LedgerId, cancellationToken))
        {
            throw new ConflictException($"Budget with name {command.Name} already exists in ledger {command.LedgerId}.");
        }
    }
}
