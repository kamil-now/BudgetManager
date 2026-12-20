using BudgetManager.Domain.Enums;
using BudgetManager.Domain.Models;

namespace BudgetManager.Domain.Entities;

public sealed class AllocationStep : Entity
{
    public required Guid AllocationId { get; init; }
    public required Guid FundId { get; init; }
    public required int Sequence { get; init; }
    public required AllocationStepType Type { get; init; }
    public decimal? Value { get; init; }

    public Allocation Allocation { get; private set; } = null!;
    public Fund Fund { get; private set; } = null!;

    internal static AllocationStep Create(Guid allocationId, Step step) => new()
    {
        AllocationId = allocationId,
        FundId = step.FundId,
        Sequence = step.Sequence,
        Type = step.Type,
        Value = step.Value
    };
}
