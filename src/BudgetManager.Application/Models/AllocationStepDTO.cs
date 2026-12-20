using BudgetManager.Application.Security;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Enums;
using BudgetManager.Domain.Models;

namespace BudgetManager.Application.Models;

public record AllocationStepDTO(Guid FundId, int Sequence, AllocationStepType Type, decimal? Value = null)
{
    public static IReadOnlyList<AllocationStepDTO> Of(IEnumerable<AllocationStep> steps)
        => [.. steps.OrderBy(x => x.Sequence).Select(x => new AllocationStepDTO(x.FundId, x.Sequence, x.Type, x.Value))];

    public static IEnumerable<Resource> ToResources(IEnumerable<AllocationStepDTO>? steps)
        => (steps ?? []).Where(x => x is not null).Select(x => x.FundId).Distinct().Select(Resource.Of<Fund>);

    public Step ToStep() => new(FundId, Sequence, Type, Value);
}
