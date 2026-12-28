using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Security;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Models;

namespace BudgetManager.Application.Commands;

public record UpdateInitialBalanceCommand(
  Guid Id,
  Guid AccountId,
  Money Value,
  string? Title
) : IRequest, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources =>
      [
        Resource.Of<Account>(AccountId),
        Resource.Of<AccountTransaction>(Id)
      ];
}

public sealed class UpdateInitialBalanceHandler(IRepository repository)
    : IRequestHandler<UpdateInitialBalanceCommand>
{
    public async Task Handle(UpdateInitialBalanceCommand command, CancellationToken cancellationToken)
    {
        command.Value.EnsureValidMoney();
        command.Title?.EnsureNotLongerThan(Constants.MaxTitleLength);

        await repository.UpdateInitialBalanceAsync(command, cancellationToken);
    }
}
