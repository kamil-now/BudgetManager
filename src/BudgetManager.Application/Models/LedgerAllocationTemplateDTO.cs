using BudgetManager.Domain.Enums;

namespace BudgetManager.Application.Models;

public record LedgerAllocationTemplateDTO(Guid Id, string Name, decimal MinimumAmount, IEnumerable<LedgerAllocationTemplateDTO.Step> Steps)
{
    public record Step(Guid FundId, string FundName, int Sequence, AllocationStepType Type, decimal? Value);
}
