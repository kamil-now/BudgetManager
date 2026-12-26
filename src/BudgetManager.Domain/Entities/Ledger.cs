using System.Linq.Expressions;
using BudgetManager.Domain.Interfaces;
using BudgetManager.Domain.Models;

namespace BudgetManager.Domain.Entities;

public class Ledger : Entity, IAccessControlled<Ledger>
{
    public required Guid OwnerId { get; set; }
    public required string Name { get; set; }

    public User Owner { get; set; } = null!;
    public virtual ICollection<Budget> Budgets { get; private set; } = [];
    public virtual ICollection<Account> Accounts { get; private set; } = [];
    public virtual ICollection<AllocationTemplate> AllocationTemplates { get; private set; } = [];

    public static Expression<Func<Ledger, Guid>> OwnerSelector => x => x.OwnerId;

    public static Ledger Create(
        Guid ownerId,
        string name,
        IEnumerable<(string Name, Money InitialBalance)> accounts,
        IEnumerable<(string Name, IEnumerable<string> FundNames)> budgets)
    {
        var ledger = new Ledger { OwnerId = ownerId, Name = name };
        foreach (var account in accounts)
        {
            ledger.Accounts.Add(Account.Open(ledger.Id, account.Name, account.InitialBalance, ledger.Accounts.Count));
        }
        foreach (var budget in budgets)
        {
            ledger.Budgets.Add(Budget.Create(ledger.Id, budget.Name, ledger.Budgets.Count, budget.FundNames));
        }
        ledger.EnsureUniqueActiveAccountNames();
        ledger.EnsureUniqueBudgetNames();
        return ledger;
    }

    /// <summary>
    /// A stored ledger without its history. Everything is active, because history cannot be added to an archived account or fund; <see cref="RestoreArchived"/> comes last.
    /// </summary>
    public static Ledger Restore(
        Guid ownerId,
        string name,
        IEnumerable<string> accountNames,
        IEnumerable<(string Name, IEnumerable<string> FundNames)> budgets)
    {
        var ledger = new Ledger { OwnerId = ownerId, Name = name };
        foreach (var accountName in accountNames)
        {
            ledger.Accounts.Add(new Account { LedgerId = ledger.Id, Name = accountName, Sequence = ledger.Accounts.Count });
        }
        foreach (var budget in budgets)
        {
            ledger.Budgets.Add(Budget.Restore(ledger.Id, budget.Name, ledger.Budgets.Count, budget.FundNames));
        }
        ledger.EnsureUniqueBudgetNames();
        return ledger;
    }

    public void RestoreArchived(IReadOnlySet<Guid> accountIds, IReadOnlySet<Guid> fundIds)
    {
        foreach (var account in Accounts.Where(x => accountIds.Contains(x.Id)))
        {
            account.IsArchived = true;
        }
        foreach (var fund in Budgets.SelectMany(x => x.Funds).Where(x => fundIds.Contains(x.Id)))
        {
            fund.IsArchived = true;
        }

        EnsureUniqueActiveAccountNames();
        foreach (var budget in Budgets)
        {
            budget.EnsureUniqueActiveFundNames();
        }
    }

    public static decimal GetUnallocated(decimal inAccounts, decimal allocatedToFunds, decimal paidFromFunds)
        => inAccounts - (allocatedToFunds + paidFromFunds);

    public IReadOnlyList<Allocation> AllocateInitialBalances(IEnumerable<(string BudgetName, string FundName, Money Value)> allocations)
    {
        var entries = allocations.ToArray();

        foreach (var (budgetName, fundName, value) in entries)
        {
            var name = $"Initial allocation to {budgetName} / {fundName}";
            if (value.Amount <= 0)
            {
                throw new DomainException($"{name} amount must be positive.");
            }
            if (!Budgets.Any(b => b.Name == budgetName && b.Funds.Any(f => f.Name == fundName)))
            {
                throw new DomainException($"{name} does not match any fund of the ledger's budgets.");
            }
        }

        if (entries.DistinctBy(x => (x.BudgetName, x.FundName, x.Value.Currency)).Count() != entries.Length)
        {
            throw new DomainException("Initial allocations must have unique funds per currency.");
        }

        var totals = Accounts
            .SelectMany(x => x.Transactions)
            .GroupBy(x => x.Value.Currency)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Value.Amount));
        var allocated = entries
            .GroupBy(x => x.Value.Currency)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Value.Amount));

        foreach (var currency in totals.Keys.Union(allocated.Keys).Order(StringComparer.Ordinal))
        {
            var total = totals.GetValueOrDefault(currency);
            var sum = allocated.GetValueOrDefault(currency);

            if (total <= 0)
            {
                if (allocated.ContainsKey(currency))
                {
                    throw new DomainException($"Nothing to allocate in {currency}.");
                }
                continue;
            }
            if (sum != total)
            {
                throw new DomainException(FormattableString.Invariant($"Initial allocations in {currency} must add up to {total} (got {sum})."));
            }
        }

        return [.. entries.GroupBy(x => x.Value.Currency).Select(currency => Allocation.CreateInitial(
            Id,
            currency.Key,
            currency.Select(x => new FundAmount(FundIdOf(x.BudgetName, x.FundName), x.Value.Amount))))];
    }

    public Account AddAccount(string name, Money initialBalance)
    {
        EnsureAccountNameFree(name, null);
        var account = Account.Open(Id, name, initialBalance, Accounts.Select(x => x.Sequence).DefaultIfEmpty(0).Min() - 1);
        Accounts.Add(account);
        return account;
    }

    public void UpdateAccount(Account account, string name, bool isArchived)
    {
        if (isArchived && name != account.Name)
        {
            account.EnsureNotArchived();
        }
        if (!isArchived)
        {
            EnsureAccountNameFree(name, account.Id);
        }
        if (account.IsArchived != isArchived)
        {
            var sequences = Accounts.Where(x => x.Id != account.Id).Select(x => x.Sequence).DefaultIfEmpty(account.Sequence).ToArray();
            account.Sequence = isArchived ? sequences.Max() + 1 : sequences.Min() - 1;
        }

        account.Name = name;
        account.IsArchived = isArchived;
    }

    public void MoveAccount(Account account, int sequence)
    {
        account.EnsureNotArchived();

        var accounts = Accounts.OrderBy(x => x.Sequence).ThenBy(x => x.Name).ToList();
        var active = accounts.Where(x => !x.IsArchived && x.Id != account.Id).ToList();
        SequencedEntity.EnsureSequenceInRange(sequence, active.Count);

        active.Insert(sequence, account);
        SequencedEntity.Renumber([.. active, .. accounts.Where(x => x.IsArchived)]);
    }

    public Budget AddBudget(string name, IEnumerable<string> fundNames)
    {
        EnsureBudgetNameFree(name, null);
        var budget = Budget.Create(Id, name, Budgets.Select(x => x.Sequence).DefaultIfEmpty(-1).Max() + 1, fundNames);
        Budgets.Add(budget);
        return budget;
    }

    public void RenameBudget(Budget budget, string name)
    {
        EnsureBudgetNameFree(name, budget.Id);
        budget.Name = name;
    }

    public AllocationTemplate AddAllocationTemplate(string name, IEnumerable<IAllocationStep> steps, IReadOnlyCollection<Fund> funds)
    {
        EnsureTemplateNameFree(name, null);
        return AddAllocationTemplate(name, new AllocationPipeline(steps), funds);
    }

    /// <summary>
    /// Does not check the name; <see cref="EnsureUniqueTemplateNames"/> checks all of them once every template is restored.
    /// </summary>
    public void RestoreAllocationTemplate(string name, IEnumerable<IAllocationStep> steps, IReadOnlyCollection<Fund> funds)
        => AddAllocationTemplate(name, AllocationPipeline.Restore(steps), funds);

    public void EnsureUniqueTemplateNames() => EnsureUniqueNames("Allocation template", AllocationTemplates.Select(x => x.Name));

    public void UpdateAllocationTemplate(AllocationTemplate template, string name, IEnumerable<IAllocationStep> steps, IReadOnlyCollection<Fund> funds)
    {
        EnsureTemplateNameFree(name, template.Id);
        template.Update(name, new AllocationPipeline(steps), funds);
    }

    public void MoveBudget(Budget budget, int sequence)
    {
        var budgets = Budgets.Where(x => x.Id != budget.Id).OrderBy(x => x.Sequence).ThenBy(x => x.Name).ToList();
        SequencedEntity.EnsureSequenceInRange(sequence, budgets.Count);

        budgets.Insert(sequence, budget);
        SequencedEntity.Renumber(budgets);
    }

    private AllocationTemplate AddAllocationTemplate(string name, AllocationPipeline pipeline, IReadOnlyCollection<Fund> funds)
    {
        var template = AllocationTemplate.Create(Id, name, pipeline, funds);
        AllocationTemplates.Add(template);
        return template;
    }

    private void EnsureAccountNameFree(string name, Guid? exceptId)
    {
        if (Accounts.Any(x => x.Id != exceptId && !x.IsArchived && x.Name == name))
        {
            throw NameTaken("Account", name);
        }
    }

    private void EnsureBudgetNameFree(string name, Guid? exceptId)
    {
        if (Budgets.Any(x => x.Id != exceptId && x.Name == name))
        {
            throw NameTaken("Budget", name);
        }
    }

    private void EnsureTemplateNameFree(string name, Guid? exceptId)
    {
        if (AllocationTemplates.Any(x => x.Id != exceptId && x.Name == name))
        {
            throw NameTaken("Allocation template", name);
        }
    }

    private void EnsureUniqueActiveAccountNames() => EnsureUniqueNames("Account", Accounts.Where(x => !x.IsArchived).Select(x => x.Name));

    private void EnsureUniqueBudgetNames() => EnsureUniqueNames("Budget", Budgets.Select(x => x.Name));

    private static void EnsureUniqueNames(string item, IEnumerable<string> names)
    {
        var duplicate = names.GroupBy(x => x).FirstOrDefault(x => x.Count() > 1);
        if (duplicate is not null)
        {
            throw NameTaken(item, duplicate.Key);
        }
    }

    private static DomainException NameTaken(string item, string name) => new($"{item} with name {name} already exists in the ledger.");

    private Guid FundIdOf(string budgetName, string fundName)
        => Budgets.Single(b => b.Name == budgetName).Funds.Single(f => f.Name == fundName).Id;
}
