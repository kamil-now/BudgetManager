using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Security;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Interfaces;
using BudgetManager.Domain.Models;

namespace BudgetManager.Application.Commands;

public record UpdateAccountTransferCommand(
  Guid Id,
  Guid AccountId,
  Guid TargetAccountId,
  Money Value,
  DateTimeOffset Date,
  string? Title
) : IRequest, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources =>
      [Resource.Of<AccountTransfer>(Id), Resource.Of<Account>(AccountId), Resource.Of<Account>(TargetAccountId)];
}

public sealed class UpdateAccountTransferHandler(IRepository repository) : IRequestHandler<UpdateAccountTransferCommand>
{
    public async Task Handle(UpdateAccountTransferCommand command, CancellationToken cancellationToken)
    {
        command.Value.EnsureValidMoney();
        command.Title?.EnsureNotLongerThan(Constants.MaxTitleLength);

        await repository.UpdateAccountTransferAsync(command, cancellationToken);
    }
}
