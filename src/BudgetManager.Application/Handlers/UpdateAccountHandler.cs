using BudgetManager.Application.Commands;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Interfaces;

namespace BudgetManager.Application.Handlers;

public sealed class UpdateAccountHandler(IEntityStore store) : IRequestHandler<UpdateAccountCommand>
{
    public async Task Handle(UpdateAccountCommand command, CancellationToken cancellationToken)
    {
        command.Id.EnsureNotEmpty();
        command.Name.EnsureNotEmpty("Account name").EnsureNotLongerThan(Constants.MaxNameLength, "Account name");

        var account = await store.GetAsync<Account>(command.Id, cancellationToken);

        if (!command.IsArchived && await store.ExistsAsync<Account>(
            x => x.LedgerId == account.LedgerId && x.Name == command.Name && x.Id != command.Id && !x.IsArchived,
            cancellationToken))
        {
            throw new ConflictException($"Account with name {command.Name} already exists in ledger {account.LedgerId}.");
        }

        if (account.IsArchived != command.IsArchived)
        {
            var sequences = (await store.GetAsync<Account>(x => x.LedgerId == account.LedgerId && x.Id != account.Id, cancellationToken))
                .Select(x => x.Sequence).DefaultIfEmpty(account.Sequence).ToArray();
            account.Sequence = command.IsArchived ? sequences.Max() + 1 : sequences.Min() - 1;
        }

        account.Name = command.Name;
        account.IsArchived = command.IsArchived;

        await store.SaveChangesAsync(cancellationToken);
    }
}
