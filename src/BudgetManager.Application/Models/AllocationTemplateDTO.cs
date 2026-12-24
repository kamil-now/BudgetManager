using BudgetManager.Domain.Enums;

namespace BudgetManager.Application.Models;

public record AllocationTemplateDTO(Guid Id, string Name, decimal MinimumAmount, IEnumerable<AllocationTemplateDTO.Step> Steps)
{
    public record Step(Guid FundId, string FundName, int Sequence, AllocationStepType Type, decimal? Value);
}
