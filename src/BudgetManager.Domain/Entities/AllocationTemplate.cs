using System.Linq.Expressions;
using BudgetManager.Domain.Enums;
using BudgetManager.Domain.Interfaces;
using BudgetManager.Domain.Models;

namespace BudgetManager.Domain.Entities;

public class AllocationTemplate : Entity, IAccessControlled<AllocationTemplate>
{
    public required Guid BudgetId { get; init; }
    public string Name { get; private set; } = null!;

    public Budget Budget { get; private set; } = null!;

    public virtual ICollection<AllocationTemplateStep> Steps { get; private set; } = [];

    public static Expression<Func<AllocationTemplate, Guid>> OwnerSelector => x => x.Budget.OwnerId;

    internal static AllocationTemplate Create(Guid budgetId, string name, AllocationPipeline pipeline, IReadOnlyCollection<Fund> funds)
    {
        EnsureValid(budgetId, pipeline, funds);

        var template = new AllocationTemplate { BudgetId = budgetId, Name = name };
        template.Steps = [.. pipeline.Steps.Select(x => AllocationTemplateStep.Create(template.Id, x))];
        return template;
    }

    internal void Update(string name, AllocationPipeline pipeline, IReadOnlyCollection<Fund> funds)
    {
        EnsureValid(BudgetId, pipeline, funds);

        Name = name;
        Steps = [.. pipeline.Steps.Select(x => AllocationTemplateStep.Create(Id, x))];
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    private static void EnsureValid(Guid budgetId, AllocationPipeline pipeline, IReadOnlyCollection<Fund> funds)
    {
        pipeline.EnsureFundsOfBudget(budgetId, funds);

        if (pipeline.Steps.Any(x => x is { Type: AllocationStepType.Fixed, Value: <= 0 }))
        {
            throw new DomainException("Allocation step amount must be greater than zero.");
        }
        if (pipeline.Steps.Any(x => x is { Type: AllocationStepType.Percent, Value: 0 }))
        {
            throw new DomainException("Allocation step percent must be greater than zero.");
        }
    }
}
