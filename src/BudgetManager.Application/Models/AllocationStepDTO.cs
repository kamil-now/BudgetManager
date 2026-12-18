using BudgetManager.Domain.Enums;
using BudgetManager.Domain.Models;

namespace BudgetManager.Application.Models;

public record AllocationStepDTO(Guid FundId, int Sequence, AllocationType Type, decimal? Value = null)
{
    public AllocationRule ToRule() => new(FundId, Sequence, Type, Value ?? 0);
}
