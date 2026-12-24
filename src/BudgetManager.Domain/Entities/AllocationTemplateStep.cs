using BudgetManager.Domain.Enums;
using BudgetManager.Domain.Interfaces;

namespace BudgetManager.Domain.Entities;

public sealed class AllocationTemplateStep : Entity, IAllocationStep
{
    public required Guid AllocationTemplateId { get; init; }
    public required Guid FundId { get; init; }
    public required int Sequence { get; init; }
    public required AllocationStepType Type { get; init; }
    public decimal? Value { get; init; }

    public AllocationTemplate AllocationTemplate { get; private set; } = null!;
    public Fund Fund { get; private set; } = null!;

    internal static AllocationTemplateStep Create(Guid templateId, IAllocationStep step) => new()
    {
        AllocationTemplateId = templateId,
        FundId = step.FundId,
        Sequence = step.Sequence,
        Type = step.Type,
        Value = step.Value
    };
}
