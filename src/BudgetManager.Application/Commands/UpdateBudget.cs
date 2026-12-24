using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Models;
using BudgetManager.Application.Security;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Entities;

namespace BudgetManager.Application.Commands;

public record UpdateBudgetCommand(
  Guid Id,
  string Name,
  IEnumerable<UpdateFundDTO> Funds
) : IRequest, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources => [Resource.Of<Budget>(Id)];
}

public sealed class UpdateBudgetHandler(IRepository repository) : IRequestHandler<UpdateBudgetCommand>
{
    public async Task Handle(UpdateBudgetCommand command, CancellationToken cancellationToken)
    {
        command.Name.EnsureNotEmpty("Budget name").EnsureNotLongerThan(Constants.MaxNameLength, "Budget name");
        command.Funds.EnsureValidFunds();

        await repository.UpdateBudgetAsync(command, cancellationToken);
    }
}
