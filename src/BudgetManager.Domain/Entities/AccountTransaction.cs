using System.Linq.Expressions;
using BudgetManager.Domain.Interfaces;
using BudgetManager.Domain.Models;

namespace BudgetManager.Domain.Entities;

public sealed class AccountTransaction : Entity, IAccessControlled<AccountTransaction>
{
    private const string InitialBalanceTitle = "Initial balance";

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
        Title = InitialBalanceTitle,
        IsInitial = true
    };

    /// <summary>
    /// Needs <see cref="Account"/>, <see cref="InTransfer"/> and <see cref="OutTransfer"/> loaded.
    /// </summary>
    public void Update(Account account, Money value, DateTimeOffset date, string? title, Fund? fund)
    {
        if (IsInTransfer)
        {
            throw new DomainException("Transaction is part of a transfer and can only be changed through the transfer.");
        }
        if (IsInitial && account.Id != AccountId)
        {
            throw new DomainException("Initial balance cannot be moved to another account.");
        }
        if (IsInitial && date != Date)
        {
            throw new DomainException("Initial balance date cannot be changed.");
        }
        if (IsInitial && fund is not null)
        {
            throw new DomainException("Initial balance cannot be paid from a fund.");
        }
        if (account.Id != AccountId && account.LedgerId != Account.LedgerId)
        {
            throw new DomainException("Transaction target account must belong to the same ledger as the current account.");
        }

        Set(account, value, date, title);
        PayFrom(fund, account);
    }

    public void EnsureDeletable()
    {
        if (IsInTransfer)
        {
            throw new DomainException("Transaction is part of a transfer and can only be deleted with the transfer.");
        }
    }

    internal void Set(Account account, Money value, DateTimeOffset date, string? title)
    {
        if (value.Amount == 0)
        {
            throw new DomainException("Transaction amount cannot be zero.");
        }
        if (value.Amount > 0 && account.IsArchived && (account.Id != AccountId || value != Value))
        {
            throw new DomainException("An archived account cannot get new money.");
        }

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
        }

        Fund = fund;
        FundId = fund?.Id;
    }
}
