using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Security;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Models;

namespace BudgetManager.Application.Commands;

public record CreateAccountCommand(
  Guid BudgetId,
  Money InitialBalance,
  string Name,
  bool IsInvestmentAccount = false
) : IRequest<Guid>, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources => [Resource.Of<Budget>(BudgetId)];
}

public sealed class CreateAccountHandler(IRepository repository) : IRequestHandler<CreateAccountCommand, Guid>
{
    public async Task<Guid> Handle(CreateAccountCommand command, CancellationToken cancellationToken)
    {
        command.Name.EnsureNotEmpty().EnsureNotLongerThan(Constants.MaxNameLength);
        command.InitialBalance.EnsureValidMoney();

        return await repository.CreateAccountAsync(command, cancellationToken);
    }
}
