using System.Linq.Expressions;
using BudgetManager.Domain.Enums;
using BudgetManager.Domain.Interfaces;
using BudgetManager.Domain.Models;
using BudgetManager.Domain.Services;

namespace BudgetManager.Domain.Entities;

public sealed class Allocation : Entity, IAccessControlled<Allocation>
{
    public Guid LedgerId { get; private set; }
    public string Currency { get; private set; } = null!;
    public DateTimeOffset Date { get; private set; }
    public string? Title { get; private set; }

    public bool IsInitial { get; private set; }

    /// <summary>
    /// The income this allocation splits; the allocation takes its date and is deleted with it.
    /// </summary>
    public Guid? IncomeId { get; private set; }

    public Ledger Ledger { get; private set; } = null!;
    public AccountTransaction? Income { get; private set; }
    public List<AllocationStep> Steps { get; private set; } = [];
    public List<FundTransaction> Transactions { get; private set; } = [];

    public decimal Total => Transactions.Sum(x => x.Value.Amount);

    public static Expression<Func<Allocation, Guid>> OwnerId => x => x.Ledger.OwnerId;

    private Allocation() { }

    public static Allocation Create(Guid ledgerId, Money total, DateTimeOffset date, IReadOnlyList<AllocationRule> steps, string? title = null)
        => New(ledgerId, total, date, false, title, steps);

    public static Allocation CreateInitial(Guid ledgerId, string currency, IEnumerable<FundAmount> amounts)
    {
        var fixedAmounts = amounts.ToArray();
        var steps = fixedAmounts.Select((x, i) => new AllocationRule(x.FundId, i, AllocationType.Fixed, x.Amount)).ToArray();
        return New(ledgerId, new Money(fixedAmounts.Sum(x => x.Amount), currency), default, true, null, steps);
    }

    public static Allocation CreateForIncome(Guid ledgerId, AccountTransaction income, IReadOnlyList<AllocationRule> steps)
    {
        if (income.Value.Amount <= 0)
        {
            throw new InvalidOperationException("Only an income can be allocated to funds.");
        }

        var allocation = New(ledgerId, income.Value, income.Date, false, null, steps);
        allocation.IncomeId = income.Id;
        return allocation;
    }

    public void Update(string currency, DateTimeOffset date, string? title)
    {
        if (IsInitial && date != Date)
        {
            throw new InvalidOperationException($"Initial allocation {Id} date cannot be changed.");
        }

        Currency = currency;
        Date = date;
        Title = title;

        foreach (var transaction in Transactions)
        {
            transaction.Date = date;
        }
    }

    public void Split(IReadOnlyList<AllocationRule> steps, decimal total)
    {
        Steps = [.. steps.Select(x => AllocationStep.Create(Id, x))];
        Transactions = [.. AllocationCalculator.Allocate(total, steps)
            .Select(x => FundTransaction.Allocate(x.FundId, new Money(x.Amount, Currency), this))];
    }

    private static Allocation New(
        Guid ledgerId,
        Money total,
        DateTimeOffset date,
        bool isInitial,
        string? title,
        IReadOnlyList<AllocationRule> steps)
    {
        var allocation = new Allocation
        {
            LedgerId = ledgerId,
            Currency = total.Currency,
            Date = date,
            Title = title,
            IsInitial = isInitial
        };
        allocation.Split(steps, total.Amount);
        return allocation;
    }
}
