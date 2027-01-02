using System.Linq.Expressions;
using BudgetManager.Domain.Interfaces;
using BudgetManager.Domain.Models;

namespace BudgetManager.Domain.Entities;

public sealed class AccountTransaction : Entity, IAccessControlled<AccountTransaction>
{
    public Guid AccountId { get; private set; }
    public Money Value { get; private set; } = null!;
    public DateTimeOffset Date { get; private set; }
    public string? Title { get; private set; }
    public bool IsInitial { get; private set; }

    public Guid? FundId { get; private set; }

    public Guid? PositionId { get; private set; }

    public Fund? Fund { get; private set; }
    public AccountTransfer? InTransfer { get; private set; }
    public AccountTransfer? OutTransfer { get; private set; }
    public Position? Position { get; private set; }
    public Position? ClosedPosition { get; private set; }
    public Account Account { get; private set; } = null!;

    private bool IsInTransfer => InTransfer is not null || OutTransfer is not null;

    public static Expression<Func<AccountTransaction, Guid>> OwnerSelector => x => x.Account.Budget.OwnerId;

    private AccountTransaction() { }

    public static AccountTransaction Create(Account account, Money value, DateTimeOffset date, string? title, Fund? fund = null, Position? position = null)
    {
        var transaction = new AccountTransaction();
        transaction.Set(account, value, date, title);
        transaction.PayFrom(fund, account);
        transaction.PaidBy(position, account);
        return transaction;
    }

    internal static AccountTransaction CreateInitialBalance(Guid accountId, Money value) => new()
    {
        AccountId = accountId,
        Value = value,
        Date = default,
        IsInitial = true
    };

    public static AccountTransaction RestoreInitialBalance(Account account, Money value, string? title) => new()
    {
        AccountId = account.Id,
        Account = account,
        Value = value,
        Date = default,
        Title = title,
        IsInitial = true
    };

    /// <summary>
    /// Needs <see cref="Account"/>, <see cref="Fund"/>, <see cref="InTransfer"/>, <see cref="OutTransfer"/> and <see cref="ClosedPosition"/> loaded, <paramref name="position"/> with its <see cref="Position.Account"/>.
    /// </summary>
    public void Update(Account account, Money value, DateTimeOffset date, string? title, Fund? fund, Position? position = null)
    {
        if (IsInTransfer)
        {
            throw new DomainException("Transaction is part of a transfer and can only be changed through the transfer.");
        }
        if (IsInitial)
        {
            throw new DomainException("Initial balance cannot be changed as an income or an expense.");
        }
        EnsureNotBooked();
        EnsureNotLocked();
        if (account.Id != AccountId && account.BudgetId != Account.BudgetId)
        {
            throw new DomainException("Transaction target account must belong to the same budget as the current account.");
        }

        Set(account, value, date, title);
        PayFrom(fund, account);
        PaidBy(position, account);
    }

    /// <summary>
    /// Needs <see cref="Account"/> and its initial <see cref="Account.Transactions"/> loaded.
    /// </summary>
    public void UpdateInitialBalance(Money value, string? title)
    {
        if (!IsInitial)
        {
            throw new DomainException("Transaction is not an initial balance.");
        }
        if (Account.Transactions.Any(x => x.IsInitial && x.Id != Id && x.Value.Currency == value.Currency))
        {
            throw new DomainException($"Initial balance in {value.Currency} already exists in the account.");
        }

        Set(Account, value, Date, title);
    }

    public void EnsureDeletable()
    {
        if (IsInTransfer)
        {
            throw new DomainException("Transaction is part of a transfer and can only be deleted with the transfer.");
        }
        EnsureNotBooked();
        EnsureNotLocked();
    }

    private void EnsureNotBooked()
    {
        if (ClosedPosition is not null)
        {
            throw new DomainException("Transaction is the result of a closed investment and can only be changed through the investment.");
        }
    }

    internal void EnsureNotLocked()
    {
        Account.EnsureNotArchived();
        if (FundId is not null)
        {
            Fund!.EnsureNotArchived();
        }
    }

    internal void Set(Account account, Money value, DateTimeOffset date, string? title)
    {
        if (value.Amount == 0)
        {
            throw new DomainException("Transaction amount cannot be zero.");
        }
        account.EnsureNotArchived();

        Account = account;
        AccountId = account.Id;
        Value = value;
        Date = date;
        Title = title;
    }

    internal void PayFrom(Fund? fund, Account account)
    {
        if (fund is not null)
        {
            if (Value.Amount >= 0)
            {
                throw new DomainException("Only an expense can be paid from a fund.");
            }
            if (fund.BudgetId != account.BudgetId)
            {
                throw new DomainException("Fund must belong to the account's budget.");
            }
            fund.EnsureNotArchived();
        }

        Fund = fund;
        FundId = fund?.Id;
    }

    private void PaidBy(Position? position, Account account)
    {
        if (position is not null)
        {
            if (Value.Amount < 0)
            {
                throw new DomainException("Only an income can be a payout of an investment.");
            }
            if (position.Account.BudgetId != account.BudgetId)
            {
                throw new DomainException("Investment must belong to the account's budget.");
            }
            if (Value.Currency != position.OpeningValue.Currency)
            {
                throw new DomainException($"A payout must be in the currency of its investment, {position.OpeningValue.Currency}.");
            }
            if (Date < position.OpenedOn)
            {
                throw new DomainException("Payout date cannot be before the opening date of the investment.");
            }
        }

        Position = position;
        PositionId = position?.Id;
    }
}
