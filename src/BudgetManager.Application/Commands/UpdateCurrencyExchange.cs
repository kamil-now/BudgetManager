using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Security;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Models;

namespace BudgetManager.Application.Commands;

public record UpdateCurrencyExchangeCommand(
  Guid Id,
  Guid AccountId,
  Guid? TargetAccountId,
  Money Buy,
  Money Sell,
  DateTimeOffset Date,
  string? Title
) : IRequest, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources => TargetAccountId is Guid targetAccountId
          ? [Resource.Of<AccountTransfer>(Id), Resource.Of<Account>(AccountId), Resource.Of<Account>(targetAccountId)]
          : [Resource.Of<AccountTransfer>(Id), Resource.Of<Account>(AccountId)];
}

public sealed class UpdateCurrencyExchangeHandler(IRepository repository) : IRequestHandler<UpdateCurrencyExchangeCommand>
{
    public async Task Handle(UpdateCurrencyExchangeCommand command, CancellationToken cancellationToken)
    {
        command.Buy.EnsureValidMoney();
        command.Sell.EnsureValidMoney();
        command.Title?.EnsureNotLongerThan(Constants.MaxTitleLength);

        await repository.UpdateCurrencyExchangeAsync(command, cancellationToken);
    }
}
