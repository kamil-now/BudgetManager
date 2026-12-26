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

    public Fund? Fund { get; private set; }
    public AccountTransfer? InTransfer { get; private set; }
    public AccountTransfer? OutTransfer { get; private set; }
    public Account Account { get; private set; } = null!;

    private bool IsInTransfer => InTransfer is not null || OutTransfer is not null;

    public static Expression<Func<AccountTransaction, Guid>> OwnerSelector => x => x.Account.Ledger.OwnerId;

    private AccountTransaction() { }

    public static AccountTransaction Create(Account account, Money value, DateTimeOffset date, string? title, Fund? fund = null)
    {
        var transaction = new AccountTransaction();
        transaction.Set(account, value, date, title);
        transaction.PayFrom(fund, account);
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
    /// Needs <see cref="Account"/>, <see cref="Fund"/>, <see cref="InTransfer"/> and <see cref="OutTransfer"/> loaded.
    /// </summary>
    public void Update(Account account, Money value, DateTimeOffset date, string? title, Fund? fund)
    {
        if (IsInTransfer)
        {
            throw new DomainException("Transaction is part of a transfer and can only be changed through the transfer.");
        }
        if (IsInitial)
        {
            throw new DomainException("Initial balance cannot be changed as an income or an expense.");
        }
        EnsureNotLocked();
        if (account.Id != AccountId && account.LedgerId != Account.LedgerId)
        {
            throw new DomainException("Transaction target account must belong to the same ledger as the current account.");
        }

        Set(account, value, date, title);
        PayFrom(fund, account);
    }

    public void UpdateInitialBalance(Money value, string? title)
    {
        if (!IsInitial)
        {
            throw new DomainException("Transaction is not an initial balance.");
        }

        Set(Account, value, Date, title);
    }

    public void EnsureDeletable()
    {
        if (IsInTransfer)
        {
            throw new DomainException("Transaction is part of a transfer and can only be deleted with the transfer.");
        }
        EnsureNotLocked();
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

    private void PayFrom(Fund? fund, Account account)
    {
        if (fund is not null)
        {
            if (Value.Amount >= 0)
            {
                throw new DomainException("Only an expense can be paid from a fund.");
            }
            if (fund.Budget.LedgerId != account.LedgerId)
            {
                throw new DomainException("Fund must belong to a budget in the account's ledger.");
            }
            fund.EnsureNotArchived();
        }

        Fund = fund;
        FundId = fund?.Id;
    }
}
