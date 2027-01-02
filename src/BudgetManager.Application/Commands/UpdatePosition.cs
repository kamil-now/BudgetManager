using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Security;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Models;

namespace BudgetManager.Application.Commands;

public record UpdatePositionCommand(
  Guid Id,
  Guid AccountId,
  Guid FundId,
  string Name,
  DateTimeOffset OpenedOn,
  Money OpeningValue,
  decimal? LastValue = null,
  decimal? TaxPercent = null,
  DateTimeOffset? LastValueDate = null,
  IEnumerable<Payout>? EarlierPayouts = null
) : IRequest, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources =>
      [Resource.Of<Position>(Id), Resource.Of<Account>(AccountId), Resource.Of<Fund>(FundId)];
}

public sealed class UpdatePositionHandler(IRepository repository) : IRequestHandler<UpdatePositionCommand>
{
    public async Task Handle(UpdatePositionCommand command, CancellationToken cancellationToken)
    {
        command.Name.EnsureNotEmpty("Investment name").EnsureNotLongerThan(Constants.MaxNameLength, "Investment name");
        command.OpeningValue.EnsureValidMoney("Opening value");
        command.LastValue?.EnsureValidAmount("Investment value");
        command.TaxPercent?.EnsureValidPercent("Tax percent");
        command.EarlierPayouts?.EnsureValidPayouts();

        await repository.UpdatePositionAsync(command, cancellationToken);
    }
}
