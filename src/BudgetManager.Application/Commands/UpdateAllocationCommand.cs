using BudgetManager.Application.Models;
using BudgetManager.Application.Security;
using BudgetManager.Domain.Entities;

namespace BudgetManager.Application.Commands;

public record UpdateAllocationCommand(
  Guid LedgerId,
  Guid Id,
  string Currency,
  decimal Amount,
  AllocationInput Allocation,
  DateTimeOffset Date,
  string? Title = null
) : IRequest, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources =>
      [
        Resource.Of<Ledger>(LedgerId),
        Resource.Of<Domain.Entities.Allocation>(Id),
        .. Allocation?.ToResources() ?? Enumerable.Empty<Resource>()
      ];
}
