using System.Linq.Expressions;
using BudgetManager.Domain.Enums;
using BudgetManager.Domain.Interfaces;
using BudgetManager.Domain.Models;

namespace BudgetManager.Domain.Entities;

public class Budget : Entity, IAccessControlled<Budget>
{
    public required Guid OwnerId { get; set; }
    public required string Name { get; set; }
    public Guid? SuccessorId { get; private set; }

    public User Owner { get; set; } = null!;
    public virtual ICollection<Account> Accounts { get; private set; } = [];
    public virtual ICollection<Fund> Funds { get; private set; } = [];
    public virtual ICollection<AllocationTemplate> AllocationTemplates { get; private set; } = [];

    public static Expression<Func<Budget, Guid>> OwnerSelector => x => x.OwnerId;

    public static Budget Create(
        Guid ownerId,
        string name,
        IEnumerable<(string Name, Money InitialBalance)> accounts,
        IEnumerable<string> fundNames)
    {
        var budget = new Budget { OwnerId = ownerId, Name = name };
        foreach (var account in accounts)
        {
            budget.Accounts.Add(Account.Open(budget.Id, account.Name, account.InitialBalance, budget.Accounts.Count));
        }
        foreach (var fundName in fundNames)
        {
            budget.Funds.Add(Fund.Create(budget.Id, fundName, budget.Funds.Count));
        }
        budget.EnsureUniqueActiveAccountNames();
        budget.EnsureUniqueActiveFundNames();
        return budget;
    }

    /// <summary>
    /// A stored budget without its history. Everything is active, because history cannot be added to an archived account or fund; <see cref="RestoreArchived"/> comes last.
    /// </summary>
    public static Budget Restore(
        Guid ownerId,
        string name,
        IEnumerable<string> accountNames,
        IEnumerable<string> fundNames)
    {
        var budget = new Budget { OwnerId = ownerId, Name = name };
        foreach (var accountName in accountNames)
        {
            budget.Accounts.Add(new Account { BudgetId = budget.Id, Name = accountName, Sequence = budget.Accounts.Count });
        }
        foreach (var fundName in fundNames)
        {
            budget.Funds.Add(Fund.Create(budget.Id, fundName, budget.Funds.Count));
        }
        return budget;
    }

    public void RestoreSuccessor(Budget successor) => SuccessorId = successor.Id;

    public void RestoreInvestmentAccounts(IReadOnlySet<Guid> accountIds)
    {
        foreach (var account in Accounts.Where(x => accountIds.Contains(x.Id)))
        {
            account.IsInvestmentAccount = true;
        }
    }

    public void RestoreArchived(IReadOnlySet<Guid> accountIds, IReadOnlySet<Guid> fundIds)
    {
        foreach (var account in Accounts.Where(x => accountIds.Contains(x.Id)))
        {
            if (OpenPositionsOf(account).Any())
            {
                throw OpenPositionsPreventArchiving("Account", account.Name);
            }
            account.IsArchived = true;
        }
        var investedFundIds = Accounts.SelectMany(OpenPositionsOf).Select(x => x.FundId).ToHashSet();
        foreach (var fund in Funds.Where(x => fundIds.Contains(x.Id)))
        {
            if (investedFundIds.Contains(fund.Id))
            {
                throw OpenPositionsPreventArchiving("Fund", fund.Name);
            }
            fund.IsArchived = true;
        }

        EnsureUniqueActiveAccountNames();
        EnsureUniqueActiveFundNames();
    }

    public void EnsureOpen()
    {
        if (SuccessorId is not null)
        {
            throw new DomainException("This operation is not allowed on a closed budget.");
        }
    }

    public void Rename(string name)
    {
        EnsureOpen();
        Name = name;
    }

    /// <summary>
    /// Needs the <see cref="Account.Positions"/> with their <see cref="Position.Payouts"/> loaded. The returned successor has to be saved together with this budget.
    /// </summary>
    public Budget Close(
        string successorName,
        IReadOnlyCollection<(string Name, Guid? ContinuedFundId)> successorFunds,
        IReadOnlyDictionary<Guid, Balance> accountBalances,
        IReadOnlyCollection<Guid>? excludedAccountIds = null,
        UserPreferences? preferences = null)
    {
        EnsureOpen();

        var accounts = AccountsToContinue(excludedAccountIds ?? []);
        EnsureContinuable([.. successorFunds.Select(x => x.ContinuedFundId).OfType<Guid>()]);
        var positions = accounts.SelectMany(OpenPositionsOf).ToArray();
        EnsureFundsContinued(positions, successorFunds);

        var successor = Restore(OwnerId, successorName, accounts.Select(x => x.Name), successorFunds.Select(x => x.Name));
        successor.EnsureUniqueActiveFundNames();

        foreach (var (account, continued) in accounts.Zip(successor.Accounts))
        {
            continued.IsInvestmentAccount = account.IsInvestmentAccount;
            if (!accountBalances.TryGetValue(account.Id, out var balance))
            {
                continue;
            }
            foreach (var (currency, amount) in balance.OrderBy(x => x.Key, StringComparer.Ordinal))
            {
                continued.Transactions.Add(AccountTransaction.RestoreInitialBalance(continued, new Money(amount, currency), null));
            }
        }

        var continuedFunds = successorFunds.Zip(successor.Funds)
            .Where(x => x.First.ContinuedFundId is not null)
            .ToDictionary(x => x.First.ContinuedFundId!.Value, x => x.Second);
        var continuedAccounts = accounts.Zip(successor.Accounts).ToDictionary(x => x.First.Id, x => x.Second);
        foreach (var position in positions)
        {
            position.ContinueIn(continuedAccounts[position.AccountId], continuedFunds[position.FundId]);
        }
        foreach (var template in AllocationTemplates.Where(x => x.Steps.All(step => continuedFunds.ContainsKey(step.FundId))).OrderBy(x => x.Name))
        {
            var steps = template.Steps.Select(x => new CopiedStep(continuedFunds[x.FundId].Id, x.Sequence, x.Type, x.Value));
            successor.RestoreAllocationTemplate(template.Name, steps, [.. successor.Funds]);
        }

        SuccessorId = successor.Id;
        preferences?.CopyDashboard(Id, successor.Id, continuedAccounts.ToDictionary(x => x.Key, x => x.Value.Id));
        return successor;
    }

    /// <summary>
    /// Needs the <see cref="Account.Positions"/> loaded.
    /// </summary>
    public void EnsurePositionsCovered(IReadOnlyDictionary<Guid, Balance> accountBalances, IReadOnlyDictionary<Guid, Balance> fundBalances)
    {
        var positions = Accounts.SelectMany(OpenPositionsOf).ToArray();
        EnsureCovered("Account", positions.GroupBy(x => (Id: x.AccountId, x.OpeningValue.Currency)), id => Accounts.Single(x => x.Id == id).Name, accountBalances);
        EnsureCovered("Fund", positions.GroupBy(x => (Id: x.FundId, x.OpeningValue.Currency)), id => Funds.Single(x => x.Id == id).Name, fundBalances);
    }

    private static IEnumerable<Position> OpenPositionsOf(Account account) => account.Positions.Where(x => !x.IsClosed);

    private static void EnsureCovered(
        string item,
        IEnumerable<IGrouping<(Guid Id, string Currency), Position>> positions,
        Func<Guid, string> nameOf,
        IReadOnlyDictionary<Guid, Balance> balances)
    {
        foreach (var group in positions)
        {
            var (id, currency) = group.Key;
            var needed = group.Sum(x => x.OpeningValue.Amount);
            if ((balances.GetValueOrDefault(id)?.GetValueOrDefault(currency) ?? 0) < needed)
            {
                throw new DomainException(FormattableString.Invariant($"{item} {nameOf(id)} must keep at least {needed:0.00} {currency} for its open investments."));
            }
        }
    }

    private void EnsureFundsContinued(IEnumerable<Position> positions, IReadOnlyCollection<(string Name, Guid? ContinuedFundId)> successorFunds)
    {
        var dropped = positions.FirstOrDefault(x => successorFunds.All(f => f.ContinuedFundId != x.FundId));
        if (dropped is not null)
        {
            throw new DomainException($"Fund {Funds.Single(x => x.Id == dropped.FundId).Name} has to be continued, because it has the open investment {dropped.Name}.");
        }
    }

    private Account[] AccountsToContinue(IReadOnlyCollection<Guid> excludedIds)
    {
        var active = Accounts.Where(x => !x.IsArchived).OrderBy(x => x.Sequence).ThenBy(x => x.Name).ToArray();
        if (active.Length == 0)
        {
            throw new DomainException("A budget needs an active account to be closed.");
        }
        if (excludedIds.Except(active.Select(x => x.Id)).Any())
        {
            throw new DomainException("Only an active account of the closed budget can be excluded.");
        }

        Account[] continued = [.. active.Where(x => !excludedIds.Contains(x.Id))];
        return continued.Length > 0 ? continued : throw new DomainException("A closed budget needs an account to continue.");
    }

    public IReadOnlyList<Allocation> AllocateInitialBalances(IEnumerable<(string FundName, Money Value)> allocations)
    {
        var entries = allocations.ToArray();

        foreach (var (fundName, value) in entries)
        {
            var name = $"Initial allocation to {fundName}";
            if (value.Amount <= 0)
            {
                throw new DomainException($"{name} amount must be positive.");
            }
            if (Funds.All(x => x.Name != fundName))
            {
                throw new DomainException($"{name} does not match any fund of the budget.");
            }
        }

        if (entries.DistinctBy(x => (x.FundName, x.Value.Currency)).Count() != entries.Length)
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
            currency.Select(x => new FundAmount(FundIdOf(x.FundName), x.Value.Amount))))];
    }

    public Account AddAccount(string name, Money initialBalance, bool isInvestmentAccount = false)
    {
        EnsureOpen();
        EnsureAccountNameFree(name, null);
        var account = Account.Open(Id, name, initialBalance, SequenceOfNew(Accounts));
        account.IsInvestmentAccount = isInvestmentAccount;
        Accounts.Add(account);
        return account;
    }

    /// <summary>
    /// Needs the <see cref="Account.Positions"/> loaded.
    /// </summary>
    public void UpdateAccount(Account account, string name, bool isArchived, bool isInvestmentAccount = false)
    {
        EnsureOpen();
        if (isArchived && name != account.Name)
        {
            account.EnsureNotArchived();
        }
        if (!isArchived)
        {
            EnsureAccountNameFree(name, account.Id);
        }
        if (isArchived && OpenPositionsOf(account).Any())
        {
            throw OpenPositionsPreventArchiving("Account", account.Name);
        }
        if (account.IsArchived != isArchived)
        {
            MoveToEdge(account, Accounts, toEnd: isArchived);
        }

        account.Name = name;
        account.IsArchived = isArchived;
        account.IsInvestmentAccount = isInvestmentAccount;
    }

    public void MoveAccount(Account account, int sequence)
    {
        EnsureOpen();
        account.EnsureNotArchived();

        var accounts = Accounts.OrderBy(x => x.Sequence).ThenBy(x => x.Name).ToLookup(x => x.IsArchived);
        MoveAmongActive(account, sequence, accounts[false], accounts[true]);
    }

    public Fund AddFund(string name)
    {
        EnsureOpen();
        EnsureFundNameFree(name, null);
        var fund = Fund.Create(Id, name, SequenceOfNew(Funds));
        Funds.Add(fund);
        return fund;
    }

    /// <summary>
    /// Needs the <see cref="Fund.Positions"/> loaded.
    /// </summary>
    public void UpdateFund(Fund fund, string name, bool isArchived)
    {
        EnsureOpen();
        if (isArchived && name != fund.Name)
        {
            fund.EnsureNotArchived();
        }
        if (!isArchived)
        {
            EnsureFundNameFree(name, fund.Id);
        }
        if (isArchived && fund.Positions.Any(x => !x.IsClosed))
        {
            throw OpenPositionsPreventArchiving("Fund", fund.Name);
        }
        if (fund.IsArchived != isArchived)
        {
            MoveToEdge(fund, Funds, toEnd: isArchived);
        }

        fund.Name = name;
        fund.IsArchived = isArchived;
    }

    public void MoveFund(Fund fund, int sequence)
    {
        EnsureOpen();
        fund.EnsureNotArchived();

        var funds = Funds.OrderBy(x => x.Sequence).ThenBy(x => x.Name).ToLookup(x => x.IsArchived);
        MoveAmongActive(fund, sequence, funds[false], funds[true]);
    }

    public AllocationTemplate AddAllocationTemplate(string name, IEnumerable<IAllocationStep> steps, IReadOnlyCollection<Fund> funds)
    {
        EnsureOpen();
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
        EnsureOpen();
        EnsureTemplateNameFree(name, template.Id);
        template.Update(name, new AllocationPipeline(steps), funds);
    }

    private AllocationTemplate AddAllocationTemplate(string name, AllocationPipeline pipeline, IReadOnlyCollection<Fund> funds)
    {
        var template = AllocationTemplate.Create(Id, name, pipeline, funds);
        AllocationTemplates.Add(template);
        return template;
    }

    private void EnsureContinuable(Guid[] fundIds)
    {
        if (fundIds.Except(Funds.Where(x => !x.IsArchived).Select(x => x.Id)).Any())
        {
            throw new DomainException("Only an active fund of the closed budget can be continued.");
        }
        if (fundIds.Distinct().Count() != fundIds.Length)
        {
            throw new DomainException("A fund of the closed budget can be continued only once.");
        }
    }

    private static int SequenceOfNew(IEnumerable<SequencedEntity> items) => items.Select(x => x.Sequence).DefaultIfEmpty(0).Min() - 1;

    private static void MoveToEdge(SequencedEntity item, IEnumerable<SequencedEntity> items, bool toEnd)
    {
        var sequences = items.Where(x => x.Id != item.Id).Select(x => x.Sequence).DefaultIfEmpty(item.Sequence).ToArray();
        item.Sequence = toEnd ? sequences.Max() + 1 : sequences.Min() - 1;
    }

    private static void MoveAmongActive(SequencedEntity item, int sequence, IEnumerable<SequencedEntity> active, IEnumerable<SequencedEntity> archived)
    {
        var items = active.Where(x => x.Id != item.Id).ToList();
        SequencedEntity.EnsureSequenceInRange(sequence, items.Count);

        items.Insert(sequence, item);
        SequencedEntity.Renumber([.. items, .. archived]);
    }

    private void EnsureAccountNameFree(string name, Guid? exceptId)
    {
        if (Accounts.Any(x => x.Id != exceptId && !x.IsArchived && x.Name == name))
        {
            throw NameTaken("Account", name);
        }
    }

    private void EnsureFundNameFree(string name, Guid? exceptId)
    {
        if (Funds.Any(x => x.Id != exceptId && !x.IsArchived && x.Name == name))
        {
            throw NameTaken("Fund", name);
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

    private void EnsureUniqueActiveFundNames() => EnsureUniqueNames("Fund", Funds.Where(x => !x.IsArchived).Select(x => x.Name));

    private static void EnsureUniqueNames(string item, IEnumerable<string> names)
    {
        var duplicate = names.GroupBy(x => x).FirstOrDefault(x => x.Count() > 1);
        if (duplicate is not null)
        {
            throw NameTaken(item, duplicate.Key);
        }
    }

    private static DomainException OpenPositionsPreventArchiving(string item, string name) => new($"{item} {name} has open investments and cannot be archived.");

    private static DomainException NameTaken(string item, string name) => new($"{item} with name {name} already exists in the budget.");

    private Guid FundIdOf(string fundName) => Funds.Single(x => x.Name == fundName).Id;

    private sealed record CopiedStep(Guid FundId, int Sequence, AllocationStepType Type, decimal? Value) : IAllocationStep;
}
