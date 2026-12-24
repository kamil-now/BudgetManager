using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Security;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Models;

namespace BudgetManager.Application.Commands;

public record CreateCurrencyExchangeCommand(
  Guid AccountId,
  Guid? TargetAccountId,
  Money Buy,
  Money Sell,
  DateTimeOffset Date,
  string? Title
) : IRequest<Guid>, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources => TargetAccountId is Guid targetAccountId
      ? [Resource.Of<Account>(AccountId), Resource.Of<Account>(targetAccountId)]
      : [Resource.Of<Account>(AccountId)];
}

public sealed class CreateCurrencyExchangeHandler(IRepository repository) : IRequestHandler<CreateCurrencyExchangeCommand, Guid>
{
    public async Task<Guid> Handle(CreateCurrencyExchangeCommand command, CancellationToken cancellationToken)
    {
        command.Buy.EnsureValidMoney();
        command.Sell.EnsureValidMoney();
        command.Title?.EnsureNotLongerThan(Constants.MaxTitleLength);

        return await repository.CreateCurrencyExchangeAsync(command, cancellationToken);
    }
}
