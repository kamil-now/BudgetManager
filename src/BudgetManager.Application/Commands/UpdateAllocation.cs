using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Models;
using BudgetManager.Application.Security;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Entities;

namespace BudgetManager.Application.Commands;

public record UpdateAllocationCommand(
  Guid Id,
  string Currency,
  decimal Amount,
  IEnumerable<AllocationStepDTO> Steps,
  DateTimeOffset Date,
  string? Title = null
) : IRequest, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources =>
      [
        Resource.Of<Allocation>(Id),
        .. AllocationStepDTO.ToResources(Steps)
      ];
}

public sealed class UpdateAllocationHandler(IRepository repository) : IRequestHandler<UpdateAllocationCommand>
{
    public async Task Handle(UpdateAllocationCommand command, CancellationToken cancellationToken)
    {
        command.Currency.EnsureValidCurrency();
        command.Amount.EnsureValidAmount();
        command.Title?.EnsureNotLongerThan(Constants.MaxTitleLength);
        command.Steps.EnsureValidAllocationSteps();

        await repository.UpdateAllocationAsync(command, cancellationToken);
    }
}
