using BudgetManager.Application.Models;
using BudgetManager.Application.Security;
using BudgetManager.Domain.Entities;

namespace BudgetManager.Application.Commands;

public record UpdateAllocationCommand(
  Guid LedgerId,
  Guid Id,
  string Currency,
  decimal Amount,
  AllocationDTO Allocation,
  DateTimeOffset Date,
  string? Title = null
) : IRequest, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources =>
      [
        Resource.Of<Ledger>(LedgerId),
        Resource.Of<Allocation>(Id),
        .. Allocation?.ToResources() ?? []
      ];
}
