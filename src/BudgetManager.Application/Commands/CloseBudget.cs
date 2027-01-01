using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Models;
using BudgetManager.Application.Security;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Entities;

namespace BudgetManager.Application.Commands;

public record CloseBudgetCommand(
  Guid BudgetId,
  string SuccessorName,
  IEnumerable<SuccessorFundDTO> Funds,
  IEnumerable<InitialFundAmountDTO>? InitialFundAmounts = null,
  IEnumerable<Guid>? ExcludedAccountIds = null
) : IRequest<Guid>, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources => [Resource.Of<Budget>(BudgetId)];
}

public sealed class CloseBudgetHandler(IRepository repository) : IRequestHandler<CloseBudgetCommand, Guid>
{
    public async Task<Guid> Handle(CloseBudgetCommand command, CancellationToken cancellationToken)
    {
        command.SuccessorName.EnsureNotEmpty("Budget name").EnsureNotLongerThan(Constants.MaxNameLength, "Budget name");

        command.Funds.EnsureNotEmpty().EnsureValidFunds();

        command.InitialFundAmounts.EnsureValidInitialFundAmounts();

        return await repository.CloseBudgetAsync(command, cancellationToken);
    }
}
