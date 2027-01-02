using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Security;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Models;

namespace BudgetManager.Application.Commands;

public record CreatePositionCommand(
  Guid AccountId,
  Guid FundId,
  string Name,
  DateTimeOffset OpenedOn,
  Money OpeningValue,
  IEnumerable<Payout>? EarlierPayouts = null
) : IRequest<Guid>, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources => [Resource.Of<Account>(AccountId), Resource.Of<Fund>(FundId)];
}

public sealed class CreatePositionHandler(IRepository repository) : IRequestHandler<CreatePositionCommand, Guid>
{
    public async Task<Guid> Handle(CreatePositionCommand command, CancellationToken cancellationToken)
    {
        command.Name.EnsureNotEmpty("Investment name").EnsureNotLongerThan(Constants.MaxNameLength, "Investment name");
        command.OpeningValue.EnsureValidMoney("Opening value");
        command.EarlierPayouts?.EnsureValidPayouts();

        return await repository.CreatePositionAsync(command, cancellationToken);
    }
}
