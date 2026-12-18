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

    public static Expression<Func<AccountTransaction, Guid>> OwnerId => x => x.Account.Ledger.OwnerId;

    private AccountTransaction() { }

    public static AccountTransaction Create(Guid accountId, Money value, DateTimeOffset date, string? title, Guid? fundId = null)
    {
        var transaction = new AccountTransaction();
        transaction.Set(accountId, value, date, title);
        transaction.PayFrom(fundId);
        return transaction;
    }

    public static AccountTransaction CreateInitialBalance(Guid accountId, Money value)
    {
        var transaction = Create(accountId, value, default, Constants.InitialBalanceTransactionTitle);
        transaction.IsInitial = true;
        return transaction;
    }

    public void Update(Guid accountId, Money value, DateTimeOffset date, string? title, Guid? fundId)
    {
        if (IsInitial && accountId != AccountId)
        {
            throw new InvalidOperationException($"Initial balance {Id} cannot be moved to another account.");
        }
        if (IsInitial && date != Date)
        {
            throw new InvalidOperationException($"Initial balance {Id} date cannot be changed.");
        }
        if (IsInitial && fundId is not null)
        {
            throw new InvalidOperationException($"Initial balance {Id} cannot be paid from a fund.");
        }

        Set(accountId, value, date, title);
        PayFrom(fundId);
    }

    private void PayFrom(Guid? fundId)
    {
        if (fundId is not null && Value.Amount >= 0)
        {
            throw new InvalidOperationException("Only an expense can be paid from a fund.");
        }

        FundId = fundId;
    }

    internal void Set(Guid accountId, Money value, DateTimeOffset date, string? title)
    {
        AccountId = accountId;
        Value = value;
        Date = date;
        Title = title;
    }
}
