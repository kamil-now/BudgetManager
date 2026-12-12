using BudgetManager.Domain.Enums;
using BudgetManager.Domain.Models;

namespace BudgetManager.Domain.Entities;

public sealed class RemainderAllocationTemplateLine : AllocationTemplateLine
{
    public override AllocationRule ToRule() => new(FundId, Sequence, AllocationType.Remainder, 0);
}
