using BudgetManager.Domain.Enums;
using BudgetManager.Domain.Models;

namespace BudgetManager.Domain.Entities;

public sealed class AllocationStep : Entity
{
    public required Guid AllocationId { get; set; }
    public required Guid FundId { get; set; }
    public required int Sequence { get; set; }
    public required AllocationType Type { get; set; }
    public decimal? Value { get; set; }

    public Allocation Allocation { get; set; } = null!;
    public Fund Fund { get; set; } = null!;

    public static AllocationStep Create(Guid allocationId, AllocationRule rule) => new()
    {
        AllocationId = allocationId,
        FundId = rule.FundId,
        Sequence = rule.Sequence,
        Type = rule.Type,
        Value = rule.Type == AllocationType.Remainder ? null : rule.Value
    };
}
