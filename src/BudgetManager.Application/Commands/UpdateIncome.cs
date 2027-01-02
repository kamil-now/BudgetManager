using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Models;
using BudgetManager.Application.Security;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Models;

namespace BudgetManager.Application.Commands;

public record UpdateIncomeCommand(
  Guid Id,
  Guid AccountId,
  Money Value,
  DateTimeOffset Date,
  string? Title,
  IEnumerable<AllocationStepDTO>? Allocations,
  Guid? PositionId = null
) : IRequest, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources =>
      [
        Resource.Of<Account>(AccountId),
        Resource.Of<AccountTransaction>(Id),
        .. AllocationStepDTO.ToResources(Allocations),
        .. PositionId is { } positionId ? [Resource.Of<Position>(positionId)] : Array.Empty<Resource>(),
      ];
}

public sealed class UpdateIncomeHandler(IRepository repository)
    : IRequestHandler<UpdateIncomeCommand>
{
    public async Task Handle(UpdateIncomeCommand command, CancellationToken cancellationToken)
    {
        command.Value.EnsureValidMoney();
        command.Value.Amount.EnsureNonnegative("Income amount");
        command.Title?.EnsureNotLongerThan(Constants.MaxTitleLength);
        command.Allocations?.EnsureValidAllocationSteps();

        await repository.UpdateIncomeAsync(command, cancellationToken);
    }
}
