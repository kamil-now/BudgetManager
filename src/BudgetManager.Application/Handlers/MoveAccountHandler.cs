using BudgetManager.Application.Commands;
using BudgetManager.Application.Validators;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Interfaces;

namespace BudgetManager.Application.Handlers;

public sealed class MoveAccountHandler(IEntityStore store) : IRequestHandler<MoveAccountCommand>
{
    public async Task Handle(MoveAccountCommand command, CancellationToken cancellationToken)
    {
        command.AccountId.EnsureNotEmpty("Account");

        var account = await store.GetAsync<Account>(command.AccountId, cancellationToken);
        if (account.IsArchived)
        {
            throw new ValidationException("An archived account cannot be moved.");
        }

        var accounts = (await store.GetAsync<Account>(x => x.LedgerId == account.LedgerId, cancellationToken))
            .OrderBy(x => x.Sequence)
            .ThenBy(x => x.Name)
            .ToList();
        var active = accounts.Where(x => !x.IsArchived && x.Id != account.Id).ToList();
        if (command.Sequence < 0 || command.Sequence > active.Count)
        {
            throw new ValidationException($"The sequence must be between 0 and {active.Count}.");
        }

        active.Insert(command.Sequence, account);
        Renumber([.. active, .. accounts.Where(x => x.IsArchived)]);

        await store.SaveChangesAsync(cancellationToken);
    }

    private static void Renumber(IEnumerable<Account> accounts)
    {
        var sequence = 0;
        foreach (var account in accounts)
        {
            account.Sequence = sequence++;
        }
    }
}
