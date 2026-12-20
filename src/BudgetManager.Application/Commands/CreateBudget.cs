using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Models;
using BudgetManager.Application.Security;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Entities;

namespace BudgetManager.Application.Commands;

public record CreateBudgetCommand(
  Guid LedgerId,
  string Name,
  IEnumerable<CreateFundDTO> Funds
) : IRequest<Guid>, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources => [Resource.Of<Ledger>(LedgerId)];
}

public sealed class CreateBudgetHandler(IRepository repository) : IRequestHandler<CreateBudgetCommand, Guid>
{
    public async Task<Guid> Handle(CreateBudgetCommand command, CancellationToken cancellationToken)
    {
        command.Name.EnsureNotEmpty("Budget name").EnsureNotLongerThan(Constants.MaxNameLength, "Budget name");
        command.Funds.EnsureNotEmpty().EnsureValidFunds();

        return await repository.CreateBudgetAsync(command, cancellationToken);
    }
}
