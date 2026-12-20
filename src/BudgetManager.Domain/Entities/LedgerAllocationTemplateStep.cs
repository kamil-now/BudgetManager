using BudgetManager.Domain.Enums;
using BudgetManager.Domain.Models;

namespace BudgetManager.Domain.Entities;

public sealed class AllocationTemplateStep : Entity
{
    public required Guid LedgerAllocationTemplateId { get; init; }
    public required Guid FundId { get; init; }
    public required int Sequence { get; init; }
    public required AllocationStepType Type { get; init; }
    public decimal? Value { get; init; }

    public AllocationTemplate LedgerAllocationTemplate { get; private set; } = null!;
    public Fund Fund { get; private set; } = null!;

    internal static AllocationTemplateStep Create(Guid templateId, Step step) => new()
    {
        LedgerAllocationTemplateId = templateId,
        FundId = step.FundId,
        Sequence = step.Sequence,
        Type = step.Type,
        Value = step.Value
    };

    public Step ToStep() => new(FundId, Sequence, Type, Value);
}
