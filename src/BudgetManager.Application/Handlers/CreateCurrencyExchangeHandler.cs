using BudgetManager.Application.Commands;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Interfaces;

namespace BudgetManager.Application.Handlers;

public sealed class CreateCurrencyExchangeHandler(IEntityStore store) : IRequestHandler<CreateCurrencyExchangeCommand, Guid>
{
    public async Task<Guid> Handle(CreateCurrencyExchangeCommand command, CancellationToken cancellationToken)
    {
        ValidateCommand(command);
        await store.EnsureAccountNotArchivedAsync(command.TargetAccountId ?? command.AccountId, cancellationToken);

        var transfer = AccountTransfer.Exchange(
            command.AccountId,
            command.TargetAccountId ?? command.AccountId,
            command.Sell,
            command.Buy,
            command.Date,
            command.Title);

        await store.CreateAsync(transfer, cancellationToken);
        await store.SaveChangesAsync(cancellationToken);

        return transfer.Id;
    }

    private static void ValidateCommand(CreateCurrencyExchangeCommand command)
    {
        command.Buy.EnsureValidPositive();
        command.Sell.EnsureValidPositive();

        if (command.Buy.Currency == command.Sell.Currency)
        {
            throw new ValidationException("Buy and sell values cannot have the same currency.");
        }

        command.Title?.EnsureNotLongerThan(Constants.MaxTitleLength);
    }
}
