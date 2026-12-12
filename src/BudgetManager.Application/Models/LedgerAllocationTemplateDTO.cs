using BudgetManager.Domain.Enums;

namespace BudgetManager.Application.Models;

public record LedgerAllocationTemplateDTO(Guid Id, string Name, decimal MinimumAmount, IEnumerable<LedgerAllocationTemplateDTO.Line> Lines)
{
    public record Line(Guid FundId, string FundName, int Sequence, AllocationType Type, decimal? Amount, decimal? Percent);
}
