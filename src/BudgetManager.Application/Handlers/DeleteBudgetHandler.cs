using BudgetManager.Application.Commands;
using BudgetManager.Application.Validators;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Interfaces;

namespace BudgetManager.Application.Handlers;

public sealed class DeleteBudgetHandler(IEntityStore store) : IRequestHandler<DeleteBudgetCommand>
{
    public async Task Handle(DeleteBudgetCommand command, CancellationToken cancellationToken)
    {
        command.Id.EnsureNotEmpty();

        var budget = await store.GetAsync<Budget>(command.Id, [x => x.Funds], cancellationToken);
        await store.DeleteFundsAsync(budget.LedgerId, [.. budget.Funds.Select(x => x.Id)], cancellationToken);
        await store.DeleteAsync<Budget>(budget.Id, cancellationToken);
        await store.SaveChangesAsync(cancellationToken);
    }
}
