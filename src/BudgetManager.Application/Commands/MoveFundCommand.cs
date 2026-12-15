using BudgetManager.Application.Security;
using BudgetManager.Domain.Entities;

namespace BudgetManager.Application.Commands;

public record MoveFundCommand(Guid FundId, Guid BudgetId, int Sequence) : IRequest, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources => [Resource.Of<Fund>(FundId), Resource.Of<Budget>(BudgetId)];
}
