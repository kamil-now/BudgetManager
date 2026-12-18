using System.Linq.Expressions;
using BudgetManager.Domain.Interfaces;
using BudgetManager.Domain.Models;
using BudgetManager.Domain.Services;

namespace BudgetManager.Domain.Entities;

/// <summary>
/// A named pipeline that splits an income between funds of any of the ledger's budgets: the lines run in sequence
/// order, each on what the lines before it left.
/// </summary>
public class LedgerAllocationTemplate : Entity, IAccessControlled<LedgerAllocationTemplate>
{
    public required Guid LedgerId { get; set; }
    public required string Name { get; set; }

    public Ledger Ledger { get; set; } = null!;

    public virtual ICollection<LedgerAllocationTemplateLine> Lines { get; set; } = [];

    public static Expression<Func<LedgerAllocationTemplate, Guid>> OwnerId => x => x.Ledger.OwnerId;

    public static LedgerAllocationTemplate Create(Guid ledgerId, string name, IEnumerable<AllocationRule> lines)
    {
        var template = new LedgerAllocationTemplate { LedgerId = ledgerId, Name = name };
        foreach (var line in lines)
        {
            template.Lines.Add(LedgerAllocationTemplateLine.Create(template.Id, line));
        }
        return template;
    }

    public void ReplaceLines(IEnumerable<AllocationRule> lines)
    {
        Lines = [.. lines.Select(x => LedgerAllocationTemplateLine.Create(Id, x))];
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public IReadOnlyList<AllocationRule> ToRules() => [.. Lines.Select(x => x.ToRule()).OrderBy(x => x.Sequence)];

    /// <summary>
    /// The smallest amount that funds every fixed line of the template fully.
    /// </summary>
    public decimal MinimumAmount() => AllocationCalculator.Minimum(ToRules());
}
