using BudgetManager.Application.Commands;
using BudgetManager.Application.Validators;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Interfaces;

namespace BudgetManager.Application.Handlers;

public sealed class UpdateAccountOrderHandler(IEntityStore store) : IRequestHandler<UpdateAccountOrderCommand>
{
    public async Task Handle(UpdateAccountOrderCommand command, CancellationToken cancellationToken)
    {
        command.LedgerId.EnsureNotEmpty();
        var ids = command.AccountIds?.ToArray() ?? [];

        var accounts = (await store.GetAsync<Account>(x => x.LedgerId == command.LedgerId, cancellationToken)).ToArray();
        var active = accounts.Where(x => !x.IsArchived).ToDictionary(x => x.Id);
        if (ids.Length != active.Count || ids.Distinct().Count() != ids.Length || ids.Any(id => !active.ContainsKey(id)))
        {
            throw new ValidationException("The order must list every active account of the ledger once.");
        }

        Account[] order = [.. ids.Select(id => active[id]), .. accounts.Where(x => x.IsArchived).OrderBy(x => x.Sequence)];
        for (var i = 0; i < order.Length; i++)
        {
            order[i].Sequence = i;
        }

        await store.SaveChangesAsync(cancellationToken);
    }
}
