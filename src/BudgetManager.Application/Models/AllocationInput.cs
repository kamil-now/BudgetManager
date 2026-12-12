using BudgetManager.Application.Security;
using BudgetManager.Domain.Entities;

namespace BudgetManager.Application.Models;

/// <summary>
/// How an income is split between funds, by exactly one of: the ledger's allocation template <see cref="TemplateId"/>,
/// or custom <see cref="Lines"/>, which follow the same pipeline rules as a template. On an update, empty
/// <see cref="Lines"/> only remove the existing allocations.
/// </summary>
public record AllocationInput(
    Guid? TemplateId = null,
    IEnumerable<AllocationLineInput>? Lines = null)
{
    /// <summary>
    /// The template and the funds the allocation touches, for the request that carries it to declare.
    /// </summary>
    public IEnumerable<Resource> ToResources()
    {
        if (TemplateId is { } templateId)
        {
            yield return Resource.Of<LedgerAllocationTemplate>(templateId);
        }
        foreach (var fundId in (Lines ?? []).Where(x => x is not null).Select(x => x.FundId).Distinct())
        {
            yield return Resource.Of<Fund>(fundId);
        }
    }

    /// <summary>
    /// Whether the allocation allocates anything: false only for the empty lines that clear an update's allocations.
    /// </summary>
    public bool AllocatesAnything => TemplateId is not null || Lines?.Any() == true;
}
