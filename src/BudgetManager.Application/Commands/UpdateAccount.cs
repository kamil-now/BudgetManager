using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Security;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Entities;

namespace BudgetManager.Application.Commands;

public record UpdateAccountCommand(
  Guid Id,
  string Name,
  bool IsArchived = false,
  bool IsInvestmentAccount = false
) : IRequest, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources => [Resource.Of<Account>(Id)];
}

public sealed class UpdateAccountHandler(IRepository repository) : IRequestHandler<UpdateAccountCommand>
{
    public async Task Handle(UpdateAccountCommand command, CancellationToken cancellationToken)
    {
        command.Name.EnsureNotEmpty("Account name").EnsureNotLongerThan(Constants.MaxNameLength, "Account name");

        await repository.UpdateAccountAsync(command, cancellationToken);
    }
}
