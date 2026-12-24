using BudgetManager.Application.Security;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Enums;
using BudgetManager.Domain.Interfaces;

namespace BudgetManager.Application.Models;

public record AllocationStepDTO(Guid FundId, int Sequence, AllocationStepType Type, decimal? Value = null) : IAllocationStep
{
    public static IReadOnlyList<AllocationStepDTO> Of(IEnumerable<AllocationStep> steps)
        => [.. steps.OrderBy(x => x.Sequence).Select(x => new AllocationStepDTO(x.FundId, x.Sequence, x.Type, x.Value))];

    public static IEnumerable<Resource> ToResources(IEnumerable<AllocationStepDTO>? steps)
        => (steps ?? []).Where(x => x is not null).Select(x => x.FundId).Distinct().Select(Resource.Of<Fund>);
}
