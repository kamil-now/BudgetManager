using BudgetManager.Domain.Enums;

namespace BudgetManager.Domain.Interfaces;

public interface IAllocationStep
{
    Guid FundId { get; }
    int Sequence { get; }
    AllocationStepType Type { get; }
    decimal? Value { get; }
}
