using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Security;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Models;

namespace BudgetManager.Application.Commands;

public record CreateExpenseCommand(
  Money Value,
  Guid AccountId,
  Guid FundId,
  DateTimeOffset Date,
  string? Title
) : IRequest<Guid>, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources =>
      [
        Resource.Of<Account>(AccountId),
        Resource.Of<Fund>(FundId)
      ];
}

public sealed class CreateExpenseHandler(IRepository repository)
    : IRequestHandler<CreateExpenseCommand, Guid>
{
    public async Task<Guid> Handle(CreateExpenseCommand command, CancellationToken cancellationToken)
    {
        command.Value.EnsureValidMoney();
        command.Title?.EnsureNotLongerThan(Constants.MaxTitleLength);

        return await repository.CreateExpenseAsync(command, cancellationToken);
    }
}
