using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Models;
using BudgetManager.Application.Security;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Models;

namespace BudgetManager.Application.Commands;

public record CreateIncomeCommand(
  Money Value,
  Guid AccountId,
  IEnumerable<AllocationStepDTO> Allocations,
  DateTimeOffset Date,
  string? Title,
  Guid? PositionId = null
) : IRequest<Guid>, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources =>
      [
        Resource.Of<Account>(AccountId),
        .. AllocationStepDTO.ToResources(Allocations),
        .. PositionId is { } positionId ? [Resource.Of<Position>(positionId)] : Array.Empty<Resource>(),
      ];
}

public sealed class CreateIncomeHandler(IRepository repository)
    : IRequestHandler<CreateIncomeCommand, Guid>
{
    public async Task<Guid> Handle(CreateIncomeCommand command, CancellationToken cancellationToken)
    {
        command.Value.EnsureValidMoney();
        command.Value.Amount.EnsureNonnegative("Income amount");
        command.Title?.EnsureNotLongerThan(Constants.MaxTitleLength);
        command.Allocations?.EnsureValidAllocationSteps();

        return await repository.CreateIncomeAsync(command, cancellationToken);
    }
}
