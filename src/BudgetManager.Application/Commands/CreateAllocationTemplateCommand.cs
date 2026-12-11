using BudgetManager.Application.Security;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Models;

namespace BudgetManager.Application.Commands;

/// <summary>
/// Creates a named allocation template of the budget. The lines are the steps of the pipeline, in sequence order.
/// </summary>
public record CreateAllocationTemplateCommand(
  Guid BudgetId,
  string Name,
  IEnumerable<AllocationLine> Lines
) : IRequest<Guid>, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources => [Resource.Of<Budget>(BudgetId)];
}
