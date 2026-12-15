using BudgetManager.Application.Commands;
using BudgetManager.Application.Validators;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Interfaces;

namespace BudgetManager.Application.Handlers;

public sealed class MoveBudgetHandler(IEntityStore store) : IRequestHandler<MoveBudgetCommand>
{
    public async Task Handle(MoveBudgetCommand command, CancellationToken cancellationToken)
    {
        command.BudgetId.EnsureNotEmpty("Budget");

        var budget = await store.GetAsync<Budget>(command.BudgetId, cancellationToken);
        var budgets = (await store.GetAsync<Budget>(x => x.LedgerId == budget.LedgerId && x.Id != budget.Id, cancellationToken))
            .OrderBy(x => x.Sequence)
            .ThenBy(x => x.Name)
            .ToList();
        if (command.Sequence < 0 || command.Sequence > budgets.Count)
        {
            throw new ValidationException($"The sequence must be between 0 and {budgets.Count}.");
        }

        budgets.Insert(command.Sequence, budget);
        Renumber(budgets);

        await store.SaveChangesAsync(cancellationToken);
    }

    private static void Renumber(IEnumerable<Budget> budgets)
    {
        var sequence = 0;
        foreach (var budget in budgets)
        {
            budget.Sequence = sequence++;
        }
    }
}
