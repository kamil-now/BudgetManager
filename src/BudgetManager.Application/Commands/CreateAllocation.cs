using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Models;
using BudgetManager.Application.Security;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Entities;

namespace BudgetManager.Application.Commands;

public record CreateAllocationCommand(
  Guid LedgerId,
  decimal Amount,
  string Currency,
  IEnumerable<AllocationStepDTO> Steps,
  DateTimeOffset? Date = null,
  string? Title = null
) : IRequest<Guid>, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources =>
      [
        Resource.Of<Ledger>(LedgerId),
        .. AllocationStepDTO.ToResources(Steps)
      ];
}

public sealed class CreateAllocationHandler(IRepository repository) : IRequestHandler<CreateAllocationCommand, Guid>
{
    public async Task<Guid> Handle(CreateAllocationCommand command, CancellationToken cancellationToken)
    {
        command.Currency.EnsureValidCurrency();
        command.Amount.EnsureValidAmount("Amount");
        command.Title?.EnsureNotLongerThan(Constants.MaxTitleLength);

        command.Steps.EnsureValidAllocationSteps();

        return await repository.CreateAllocationAsync(command, cancellationToken);
    }
}
