using System.Linq.Expressions;
using BudgetManager.Domain.Enums;
using BudgetManager.Domain.Interfaces;
using BudgetManager.Domain.Models;

namespace BudgetManager.Domain.Entities;

public class AllocationTemplate : Entity, IAccessControlled<AllocationTemplate>
{
    public required Guid LedgerId { get; init; }
    public string Name { get; private set; } = null!;

    public Ledger Ledger { get; private set; } = null!;

    public virtual ICollection<AllocationTemplateStep> Steps { get; private set; } = [];

    public static Expression<Func<AllocationTemplate, Guid>> OwnerSelector => x => x.Ledger.OwnerId;

    internal static AllocationTemplate Create(Guid ledgerId, string name, AllocationPipeline pipeline, IReadOnlyCollection<Fund> funds)
    {
        EnsureValid(ledgerId, pipeline, funds);

        var template = new AllocationTemplate { LedgerId = ledgerId, Name = name };
        template.Steps = [.. pipeline.Steps.Select(x => AllocationTemplateStep.Create(template.Id, x))];
        return template;
    }

    internal void Update(string name, AllocationPipeline pipeline, IReadOnlyCollection<Fund> funds)
    {
        EnsureValid(LedgerId, pipeline, funds);

        Name = name;
        Steps = [.. pipeline.Steps.Select(x => AllocationTemplateStep.Create(Id, x))];
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    private static void EnsureValid(Guid ledgerId, AllocationPipeline pipeline, IReadOnlyCollection<Fund> funds)
    {
        pipeline.EnsureFundsOfLedger(ledgerId, funds);

        if (pipeline.TakesBack || pipeline.Steps.Any(x => x is { Type: AllocationStepType.Fixed, Value: 0 }))
        {
            throw new DomainException("Allocation step amount must be greater than zero.");
        }
        if (pipeline.Steps.Any(x => x is { Type: AllocationStepType.Percent, Value: 0 }))
        {
            throw new DomainException("Allocation step percent must be greater than zero.");
        }
    }
}
