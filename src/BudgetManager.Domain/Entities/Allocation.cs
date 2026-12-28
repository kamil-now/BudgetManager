using System.Linq.Expressions;
using BudgetManager.Domain.Enums;
using BudgetManager.Domain.Interfaces;
using BudgetManager.Domain.Models;

namespace BudgetManager.Domain.Entities;

public sealed class Allocation : Entity, IAccessControlled<Allocation>
{
    public Guid BudgetId { get; private set; }
    public string Currency { get; private set; } = null!;
    public DateTimeOffset Date { get; private set; }
    public string? Title { get; private set; }

    public bool IsInitial { get; private set; }

    public Guid? IncomeId { get; private set; }

    public Budget Budget { get; private set; } = null!;
    public AccountTransaction? Income { get; private set; }
    public List<AllocationStep> Steps { get; private set; } = [];
    public List<FundTransaction> Transactions { get; private set; } = [];

    public decimal Total => Transactions.Sum(x => x.Amount);

    public static Expression<Func<Allocation, Guid>> OwnerSelector => x => x.Budget.OwnerId;

    private Allocation() { }

    public static Allocation Create(
        Guid budgetId,
        Money total,
        DateTimeOffset? date,
        string? title,
        IEnumerable<IAllocationStep> steps,
        IReadOnlyCollection<Fund> funds)
    {
        var allocation = new Allocation
        {
            BudgetId = budgetId,
            Currency = total.Currency,
            Date = date ?? new DateTimeOffset(DateTimeOffset.UtcNow.UtcDateTime.Date, TimeSpan.Zero),
            Title = title
        };
        allocation.Split(total, new AllocationPipeline(steps), funds);
        return allocation;
    }

    public static Allocation CreateInitial(Guid budgetId, string currency, IEnumerable<FundAmount> amounts)
    {
        var fundAmounts = amounts.ToArray();
        var allocation = new Allocation
        {
            BudgetId = budgetId,
            Currency = currency,
            IsInitial = true
        };
        allocation.Steps = [.. fundAmounts.Select((x, i) => new AllocationStep { AllocationId = allocation.Id, FundId = x.FundId, Sequence = i, Type = AllocationStepType.Fixed, Value = x.Amount })];
        allocation.Transactions = [.. fundAmounts.Select(x => FundTransaction.Allocate(x.FundId, x.Amount, allocation))];
        return allocation;
    }

    /// <summary>
    /// Needs the income's <see cref="AccountTransaction.Account"/> loaded.
    /// </summary>
    public static Allocation CreateForIncome(AccountTransaction income, IEnumerable<IAllocationStep> steps, IReadOnlyCollection<Fund> funds)
    {
        var pipeline = new AllocationPipeline(steps);
        EnsureCanAllocate(income, pipeline);

        var allocation = NewForIncome(income);
        allocation.Split(income.Value, pipeline, funds);
        return allocation;
    }

    /// <summary>
    /// Stored amounts are kept as they are instead of being split again.
    /// </summary>
    public static Allocation Restore(Guid budgetId, string currency, DateTimeOffset date, string? title, IEnumerable<IAllocationStep> steps, IReadOnlyList<FundAmount> amounts, IReadOnlyCollection<Fund> funds)
    {
        var allocation = new Allocation { BudgetId = budgetId, Currency = currency, Date = date, Title = title };
        allocation.Keep(AllocationPipeline.Restore(steps), amounts, funds);
        return allocation;
    }

    public static Allocation RestoreInitial(Guid budgetId, string currency, string? title, IEnumerable<IAllocationStep> steps, IReadOnlyList<FundAmount> amounts, IReadOnlyCollection<Fund> funds)
    {
        var allocation = new Allocation { BudgetId = budgetId, Currency = currency, Title = title, IsInitial = true };
        allocation.Keep(AllocationPipeline.Restore(steps), amounts, funds);
        return allocation;
    }

    /// <summary>
    /// Needs the income's <see cref="AccountTransaction.Account"/> loaded.
    /// </summary>
    public static Allocation RestoreForIncome(AccountTransaction income, IEnumerable<IAllocationStep> steps, IReadOnlyList<FundAmount> amounts, IReadOnlyCollection<Fund> funds)
    {
        var pipeline = AllocationPipeline.Restore(steps);
        EnsureCanAllocate(income, pipeline);

        var allocation = NewForIncome(income);
        allocation.Keep(pipeline, amounts, funds);
        if (allocation.Total > income.Value.Amount)
        {
            throw new DomainException("Allocated amounts cannot be more than the income.");
        }
        return allocation;
    }

    public void Update(Money total, DateTimeOffset date, string? title, IEnumerable<IAllocationStep> steps, IReadOnlyCollection<Fund> funds)
    {
        EnsureNotOfIncome();
        if (IsInitial && date != Date)
        {
            throw new DomainException("Initial allocation date cannot be changed.");
        }
        EnsureNotLocked();

        Currency = total.Currency;
        Date = date;
        Title = title;
        Split(total, new AllocationPipeline(steps), funds);
    }

    public void EnsureNotOfIncome()
    {
        if (IncomeId is not null)
        {
            throw new DomainException("Allocation of an income can only be changed through the income.");
        }
    }

    public void EnsureNotLocked()
    {
        foreach (var transaction in Transactions)
        {
            transaction.Fund.EnsureNotArchived();
        }
    }

    public void FollowIncome(AccountTransaction income)
    {
        EnsureNotLocked();
        if (income.Value.Currency != Currency || income.Value.Amount <= 0 || income.Value.Amount < Total)
        {
            throw new DomainException("Transaction has fund allocations; send a new allocation.");
        }

        Date = income.Date;
    }

    private static void EnsureCanAllocate(AccountTransaction income, AllocationPipeline pipeline)
    {
        if (income.Value.Amount <= 0)
        {
            throw new DomainException("Only an income can be allocated to funds.");
        }
        if (income.IsInitial)
        {
            throw new DomainException("Initial balance cannot be allocated to funds.");
        }
        if (pipeline.Steps.Any(x => x.Value < 0))
        {
            throw new DomainException("Allocation step amount must be greater than zero.");
        }
    }

    private static Allocation NewForIncome(AccountTransaction income) => new()
    {
        BudgetId = income.Account.BudgetId,
        Currency = income.Value.Currency,
        Date = income.Date,
        IncomeId = income.Id
    };

    private void Keep(AllocationPipeline pipeline, IReadOnlyList<FundAmount> amounts, IReadOnlyCollection<Fund> funds)
    {
        pipeline.EnsureFundsOfBudget(BudgetId, funds);
        if (amounts.Count == 0)
        {
            throw new DomainException("Allocation does not allocate anything to funds.");
        }
        if (amounts.Any(x => x.Amount == 0))
        {
            throw new DomainException("Allocated amount cannot be zero.");
        }

        var fundsWithStep = pipeline.Steps.Select(x => x.FundId).ToHashSet();
        if (amounts.Any(x => !fundsWithStep.Contains(x.FundId)))
        {
            throw new DomainException("Every allocated amount needs a step of its fund.");
        }
        var fundsWithNegativeStep = pipeline.Steps.Where(x => x.Value < 0).Select(x => x.FundId).ToHashSet();
        if (amounts.Any(x => x.Amount < 0 && !fundsWithNegativeStep.Contains(x.FundId)))
        {
            throw new DomainException("An amount taken out of a fund needs a step that takes money out of it.");
        }

        Steps = [.. pipeline.Steps.Select(x => AllocationStep.Create(Id, x))];
        Transactions = [.. amounts.Select(x => FundTransaction.Allocate(x.FundId, x.Amount, this))];
    }

    private void Split(Money total, AllocationPipeline pipeline, IReadOnlyCollection<Fund> funds)
    {
        pipeline.EnsureFundsOfBudget(BudgetId, funds);

        var shares = pipeline.Allocate(total);
        if (shares.Count == 0)
        {
            throw new DomainException("Allocation does not allocate anything to funds.");
        }
        foreach (var fund in funds.Where(x => shares.Any(s => s.FundId == x.Id)))
        {
            fund.EnsureNotArchived();
        }

        Steps = [.. pipeline.Steps.Select(x => AllocationStep.Create(Id, x))];
        Transactions = [.. shares.Select(x => FundTransaction.Allocate(x.FundId, x.Amount, this))];
    }
}
