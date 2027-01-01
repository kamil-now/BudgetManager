using System.Linq.Expressions;
using BudgetManager.Domain.Enums;
using BudgetManager.Domain.Interfaces;
using BudgetManager.Domain.Models;

namespace BudgetManager.Domain.Entities;

public sealed class Position : Entity, IAccessControlled<Position>
{
    public Guid AccountId { get; private set; }
    public Guid FundId { get; private set; }
    public string Name { get; private set; } = null!;
    public DateTimeOffset OpenedOn { get; private set; }
    public Money OpeningValue { get; private set; } = null!;

    // The current value of an open position or the closing value of a closed one; null means it was never updated and is still the opening value.
    public decimal? LastValue { get; private set; }
    public DateTimeOffset? LastValueDate { get; private set; }

    public bool IsClosed { get; private set; }
    public decimal? TaxPercent { get; private set; }
    public Guid? ResultId { get; private set; }

    // The payouts whose money is already in the initial balance, in the currency of the position; the others are the linked incomes.
    public IReadOnlyList<Payout> EarlierPayouts { get; private set; } = [];

    public Account Account { get; private set; } = null!;
    public Fund Fund { get; private set; } = null!;
    public AccountTransaction? Result { get; private set; }
    public ICollection<AccountTransaction> Payouts { get; private set; } = [];

    public static Expression<Func<Position, Guid>> OwnerSelector => x => x.Account.Budget.OwnerId;

    private Position() { }

    public static Position Create(Account account, Fund fund, string name, DateTimeOffset openedOn, Money openingValue, IEnumerable<Payout>? earlierPayouts = null)
    {
        var position = new Position();
        position.Set(account, fund, name, openedOn, openingValue);
        position.SetEarlierPayouts(earlierPayouts);
        return position;
    }

    /// <summary>
    /// A stored position, added to its account. A closed one books its result again, and <paramref name="allocation"/> is the allocation of a gain, which has to be saved with it.
    /// </summary>
    public static Position Restore(
        Account account,
        Fund fund,
        string name,
        DateTimeOffset openedOn,
        Money openingValue,
        decimal? lastValue,
        DateTimeOffset? lastValueDate,
        bool isClosed,
        decimal? taxPercent,
        IEnumerable<Payout> earlierPayouts,
        out Allocation? allocation)
    {
        var position = Create(account, fund, name, openedOn, openingValue, earlierPayouts);
        EnsureValidTaxPercent(taxPercent);
        position.TaxPercent = taxPercent;

        allocation = null;
        if (isClosed)
        {
            if (lastValue is null || lastValueDate is null)
            {
                throw ClosingValueMissing();
            }
            allocation = position.Book(lastValueDate.Value, lastValue.Value);
            position.IsClosed = true;
        }
        else
        {
            if (lastValue is null != lastValueDate is null)
            {
                throw new DomainException("An investment value and its date belong together.");
            }
            EnsureValidValue(lastValue);
            position.LastValue = lastValue;
            position.LastValueDate = lastValueDate;
        }

        account.Positions.Add(position);
        return position;
    }

    /// <summary>
    /// Needs <see cref="Payouts"/> loaded.
    /// </summary>
    public IEnumerable<Payout> AllPayouts() => EarlierPayouts.Concat(Payouts.Select(x => new Payout(x.Date, x.Value.Amount)));

    /// <summary>
    /// Needs <see cref="Account"/>, <see cref="Fund"/>, <see cref="Result"/> and <see cref="Payouts"/> loaded. Returns the new allocation of the booked income, which has to be saved in place of the old one.
    /// </summary>
    public Allocation? Update(
        Account account,
        Fund fund,
        string name,
        DateTimeOffset openedOn,
        Money openingValue,
        decimal? lastValue,
        decimal? taxPercent,
        DateTimeOffset? closedOn,
        IEnumerable<Payout>? earlierPayouts = null)
    {
        EnsureNotLocked();
        if (account.BudgetId != Account.BudgetId)
        {
            throw new DomainException("Investment target account must belong to the same budget as the current account.");
        }
        EnsureValidTaxPercent(taxPercent);
        if (!IsClosed && closedOn is not null)
        {
            throw new DomainException("Only a closed investment has a closing date.");
        }
        if (openingValue.Currency != OpeningValue.Currency && AllPayouts().Any())
        {
            throw new DomainException("The currency of an investment with payouts cannot be changed.");
        }
        if (Payouts.Any(x => x.Date < openedOn))
        {
            throw new DomainException("Opening date cannot be after the first payout.");
        }

        Set(account, fund, name, openedOn, openingValue);
        SetEarlierPayouts(earlierPayouts);
        TaxPercent = taxPercent;

        if (IsClosed)
        {
            if (lastValue is null || closedOn is null)
            {
                throw ClosingValueMissing();
            }
            return Book(closedOn.Value, lastValue.Value);
        }

        if (lastValue != LastValue)
        {
            EnsureValidValue(lastValue);
            LastValue = lastValue;
            LastValueDate = lastValue is null ? null : new DateTimeOffset(DateTimeOffset.UtcNow.UtcDateTime.Date, TimeSpan.Zero);
        }
        return null;
    }

    /// <summary>
    /// Needs <see cref="Account"/> and <see cref="Fund"/> loaded. Returns the allocation of the booked income, which has to be saved with the position.
    /// </summary>
    public Allocation? Close(DateTimeOffset closedOn, decimal value)
    {
        if (IsClosed)
        {
            throw new DomainException("Investment is already closed.");
        }
        EnsureNotLocked();

        var allocation = Book(closedOn, value);
        IsClosed = true;
        return allocation;
    }

    /// <summary>
    /// Needs <see cref="Account"/> and <see cref="Fund"/> loaded. The booked transaction has to be deleted.
    /// </summary>
    public void Reopen()
    {
        if (!IsClosed)
        {
            throw new DomainException("Investment is not closed.");
        }
        EnsureNotLocked();

        IsClosed = false;
        Result = null;
        ResultId = null;
    }

    /// <summary>
    /// Needs <see cref="Payouts"/> loaded. Adds to the account of a successor budget a copy that holds every payout as an earlier one, because their money is in its initial balance.
    /// </summary>
    internal void ContinueIn(Account account, Fund fund)
    {
        var position = Create(account, fund, Name, OpenedOn, OpeningValue, AllPayouts());
        position.LastValue = LastValue;
        position.LastValueDate = LastValueDate;
        position.TaxPercent = TaxPercent;
        position.CreatedAt = CreatedAt;
        account.Positions.Add(position);
    }

    public void EnsureNotLocked()
    {
        Account.EnsureNotArchived();
        Fund.EnsureNotArchived();
    }

    private void Set(Account account, Fund fund, string name, DateTimeOffset openedOn, Money openingValue)
    {
        if (fund.BudgetId != account.BudgetId)
        {
            throw new DomainException("Fund must belong to the account's budget.");
        }
        account.EnsureNotArchived();
        fund.EnsureNotArchived();
        if (openingValue.Amount <= 0)
        {
            throw new DomainException("Opening value must be greater than zero.");
        }

        Account = account;
        AccountId = account.Id;
        Fund = fund;
        FundId = fund.Id;
        Name = name;
        OpenedOn = openedOn;
        OpeningValue = openingValue;
    }

    private void SetEarlierPayouts(IEnumerable<Payout>? payouts)
    {
        Payout[] ordered = [.. (payouts ?? []).OrderBy(x => x.Date)];
        if (ordered.Any(x => x.Amount <= 0))
        {
            throw new DomainException("Payout amount must be greater than zero.");
        }
        if (ordered.Any(x => x.Date < OpenedOn))
        {
            throw new DomainException("Payout date cannot be before the opening date.");
        }

        EarlierPayouts = ordered;
    }

    private static DomainException ClosingValueMissing() => new("A closed investment needs a closing value and date.");

    private static void EnsureValidTaxPercent(decimal? taxPercent)
    {
        if (taxPercent is < 0 or > 100)
        {
            throw new DomainException("Tax percent must be between 0 and 100.");
        }
    }

    private static void EnsureValidValue(decimal? value)
    {
        if (value < 0)
        {
            throw new DomainException("Investment value cannot be negative.");
        }
    }

    // The booked transaction is changed in place, so it keeps its place in the list.
    private Allocation? Book(DateTimeOffset closedOn, decimal closingValue)
    {
        if (closedOn < OpenedOn)
        {
            throw new DomainException("Closing date cannot be before the opening date.");
        }
        EnsureValidValue(closingValue);

        LastValue = closingValue;
        LastValueDate = closedOn;

        var gain = closingValue - OpeningValue.Amount;
        if (gain == 0)
        {
            Result = null;
            ResultId = null;
            return null;
        }

        var value = OpeningValue with { Amount = gain };
        var expenseFund = gain < 0 ? Fund : null;
        if (Result is null)
        {
            Result = AccountTransaction.Create(Account, value, closedOn, Name, expenseFund);
            ResultId = Result.Id;
        }
        else
        {
            Result.Set(Account, value, closedOn, Name);
            Result.PayFrom(expenseFund, Account);
        }

        return gain > 0 ? Allocation.CreateForIncome(Result, [new FundStep(FundId)], [Fund]) : null;
    }

    private sealed record FundStep(Guid FundId) : IAllocationStep
    {
        public int Sequence => 0;
        public AllocationStepType Type => AllocationStepType.Remainder;
        public decimal? Value => null;
    }
}
