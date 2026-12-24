using System.Linq.Expressions;
using BudgetManager.Domain.Enums;
using BudgetManager.Domain.Interfaces;
using BudgetManager.Domain.Models;

namespace BudgetManager.Domain.Entities;

public sealed class Allocation : Entity, IAccessControlled<Allocation>
{
    public Guid LedgerId { get; private set; }
    public string Currency { get; private set; } = null!;
    public DateTimeOffset Date { get; private set; }
    public string? Title { get; private set; }

    public bool IsInitial { get; private set; }

    public Guid? IncomeId { get; private set; }

    public Ledger Ledger { get; private set; } = null!;
    public AccountTransaction? Income { get; private set; }
    public List<AllocationStep> Steps { get; private set; } = [];
    public List<FundTransaction> Transactions { get; private set; } = [];

    public decimal Total => Transactions.Sum(x => x.Amount);

    public static Expression<Func<Allocation, Guid>> OwnerSelector => x => x.Ledger.OwnerId;

    private Allocation() { }

    public static Allocation Create(
        Guid ledgerId,
        Money total,
        DateTimeOffset? date,
        string? title,
        IEnumerable<IAllocationStep> steps,
        IReadOnlyCollection<Fund> funds)
    {
        var allocation = new Allocation
        {
            LedgerId = ledgerId,
            Currency = total.Currency,
            Date = date ?? new DateTimeOffset(DateTimeOffset.UtcNow.UtcDateTime.Date, TimeSpan.Zero),
            Title = title
        };
        allocation.Split(total, new AllocationPipeline(steps), funds);
        return allocation;
    }

    public static Allocation CreateInitial(Guid ledgerId, string currency, IEnumerable<FundAmount> amounts)
    {
        var fundAmounts = amounts.ToArray();
        var allocation = new Allocation
        {
            LedgerId = ledgerId,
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

        var allocation = new Allocation
        {
            LedgerId = income.Account.LedgerId,
            Currency = income.Value.Currency,
            Date = income.Date,
            IncomeId = income.Id
        };
        allocation.Split(income.Value, pipeline, funds);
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

    private void Split(Money total, AllocationPipeline pipeline, IReadOnlyCollection<Fund> funds)
    {
        pipeline.EnsureFundsOfLedger(LedgerId, funds);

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
