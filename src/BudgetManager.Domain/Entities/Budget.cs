using System.Linq.Expressions;
using BudgetManager.Domain.Interfaces;

namespace BudgetManager.Domain.Entities;

public class Budget : SequencedEntity, IAccessControlled<Budget>
{
    public required Guid LedgerId { get; init; }
    public string Name { get; internal set; } = null!;

    public Ledger Ledger { get; private set; } = null!;
    public virtual ICollection<Fund> Funds { get; private set; } = [];

    public static Expression<Func<Budget, Guid>> OwnerSelector => x => x.Ledger.OwnerId;

    internal static Budget Create(Guid ledgerId, string name, int sequence, IEnumerable<string> fundNames)
    {
        var budget = Restore(ledgerId, name, sequence, fundNames);
        budget.EnsureUniqueActiveFundNames();
        return budget;
    }

    internal static Budget Restore(Guid ledgerId, string name, int sequence, IEnumerable<string> fundNames)
    {
        var budget = new Budget { LedgerId = ledgerId, Name = name, Sequence = sequence };
        foreach (var fundName in fundNames)
        {
            budget.NewFund(fundName);
        }
        return budget;
    }

    internal void EnsureUniqueActiveFundNames()
        => EnsureUniqueActiveNames([.. Funds.Where(x => !x.IsArchived).Select(x => x.Name)]);

    public IReadOnlyList<Fund> ReplaceFunds(IReadOnlyList<(Guid? Id, string Name, bool IsArchived)> funds)
    {
        var ids = funds.Where(x => x.Id is not null).Select(x => x.Id!.Value).ToArray();
        var kept = ids.ToHashSet();
        if (kept.Count != ids.Length)
        {
            throw new DomainException("A fund cannot be listed more than once.");
        }

        var existing = Funds.ToDictionary(x => x.Id);
        var unknown = funds.Select(x => x.Id).FirstOrDefault(id => id is { } value && !existing.ContainsKey(value));
        if (unknown is not null)
        {
            throw new DomainException($"Fund {unknown} is not a fund of budget {Id}.");
        }
        EnsureUniqueActiveNames([.. funds.Where(x => !x.IsArchived).Select(x => x.Name)]);

        var archivedBefore = existing.Values.Where(x => x.IsArchived).OrderBy(x => x.Sequence).ToArray();
        var removed = existing.Values.Where(x => !kept.Contains(x.Id) && !x.IsArchived).ToArray();

        var listed = new List<Fund>();
        foreach (var (id, name, isArchived) in funds)
        {
            var fund = id is { } existingId ? existing[existingId] : NewFund(name);
            if (isArchived && name != fund.Name)
            {
                fund.EnsureNotArchived();
            }
            fund.Name = name;
            fund.IsArchived = isArchived;
            listed.Add(fund);
        }

        SequencedEntity.Renumber([
            .. listed.Where(x => !x.IsArchived),
            .. archivedBefore.Where(x => x.IsArchived),
            .. listed.Where(x => x.IsArchived && !archivedBefore.Contains(x))]);

        return removed;
    }

    public void MoveFund(Fund fund, Budget target, int sequence)
    {
        fund.EnsureNotArchived();

        var active = target.Funds.Where(x => !x.IsArchived && x.Id != fund.Id).OrderBy(x => x.Sequence).ToList();
        EnsureSequenceInRange(sequence, active.Count);

        if (Id != target.Id)
        {
            if (target.LedgerId != LedgerId)
            {
                throw new DomainException("A fund can only move to a budget of the same ledger.");
            }
            if (Funds.Count == 1)
            {
                throw new DomainException("A budget must keep at least one fund.");
            }
            EnsureUniqueActiveNames([.. active.Select(x => x.Name), fund.Name]);

            fund.BudgetId = target.Id;
            SequencedEntity.Renumber(Funds.Where(x => x.Id != fund.Id).OrderBy(x => x.Sequence));
        }

        active.Insert(sequence, fund);
        SequencedEntity.Renumber([.. active, .. target.Funds.Where(x => x.IsArchived).OrderBy(x => x.Sequence)]);
    }

    private Fund NewFund(string name)
    {
        var fund = new Fund
        {
            Budget = this,
            BudgetId = Id,
            Name = name,
            Sequence = Funds.Count
        };
        Funds.Add(fund);
        return fund;
    }

    private static void EnsureUniqueActiveNames(string[] names)
    {
        if (names.Distinct().Count() != names.Length)
        {
            throw new DomainException("Fund names in a budget must be unique.");
        }
    }
}
