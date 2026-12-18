using BudgetManager.Application.Models;
using BudgetManager.Application.Security;
using BudgetManager.Domain.Entities;

namespace BudgetManager.Application.Commands;

public record CreateAllocationCommand(
  Guid LedgerId,
  string Currency,
  AllocationDTO Allocation,
  decimal? Amount = null,
  DateTimeOffset? Date = null,
  string? Title = null
) : IRequest<Guid>, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources =>
      [Resource.Of<Ledger>(LedgerId), .. Allocation?.ToResources() ?? Enumerable.Empty<Resource>()];
}
