using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Security;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Models;

namespace BudgetManager.Application.Commands;

public record UpdateExpenseCommand(
  Guid Id,
  Guid AccountId,
  Guid FundId,
  Money Value,
  DateTimeOffset Date,
  string? Title
) : IRequest, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources =>
      [
        Resource.Of<Account>(AccountId),
        Resource.Of<AccountTransaction>(Id),
        Resource.Of<Fund>(FundId)
      ];
}

public sealed class UpdateExpenseHandler(IRepository repository)
    : IRequestHandler<UpdateExpenseCommand>
{
    public async Task Handle(UpdateExpenseCommand command, CancellationToken cancellationToken)
    {
        command.Value.EnsureValidMoney();
        command.Title?.EnsureNotLongerThan(Constants.MaxTitleLength);

        await repository.UpdateExpenseAsync(command, cancellationToken);
    }
}
