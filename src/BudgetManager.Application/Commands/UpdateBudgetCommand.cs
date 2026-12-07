using BudgetManager.Application.Models;
using BudgetManager.Application.Security;
using BudgetManager.Domain.Entities;

namespace BudgetManager.Application.Commands;

public record UpdateBudgetCommand(
  Guid Id,
  string Name,
  IEnumerable<UpdateFundDTO> Funds
) : IRequest, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources => [Resource.Of<Budget>(Id)];
}
