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

    public static LedgerAllocationTemplate Create(Guid ledgerId, string name, IEnumerable<AllocationLine> lines)
    {
        var template = new LedgerAllocationTemplate { LedgerId = ledgerId, Name = name };
        foreach (var line in lines)
        {
            template.Lines.Add(LedgerAllocationTemplateLine.Create(template.Id, line));
        }
        return template;
    }

    /// <summary>
    /// Replaces the template's lines with <paramref name="lines"/> wholesale.
    /// </summary>
    /// <returns>
    /// The lines added. Their ids are set already, so a tracked template's new lines have to be added to the store
    /// explicitly; found only through <see cref="Lines"/> they would be taken for existing rows.
    /// </returns>
    public IReadOnlyList<LedgerAllocationTemplateLine> ReplaceLines(IEnumerable<AllocationLine> lines)
    {
        var added = lines.Select(x => LedgerAllocationTemplateLine.Create(Id, x)).ToArray();

        Lines.Clear();
        foreach (var line in added)
        {
            Lines.Add(line);
        }

        UpdatedAt = DateTimeOffset.UtcNow;

        return added;
    }

    public IReadOnlyList<AllocationRule> ToRules() => [.. Lines.Select(x => x.ToRule()).OrderBy(x => x.Sequence)];

    /// <summary>
    /// The smallest amount that funds every fixed line of the template fully.
    /// </summary>
    public decimal MinimumAmount() => AllocationCalculator.Minimum(ToRules());
}
