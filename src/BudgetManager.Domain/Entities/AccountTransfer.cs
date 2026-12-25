using System.Linq.Expressions;
using BudgetManager.Domain.Interfaces;
using BudgetManager.Domain.Models;

namespace BudgetManager.Domain.Entities;

public sealed class AccountTransfer : Entity, IAccessControlled<AccountTransfer>
{
    public required Guid IncomeId { get; init; }
    public required Guid ExpenseId { get; init; }

    public AccountTransaction Income { get; private set; } = null!;
    public AccountTransaction Expense { get; private set; } = null!;

    public bool IsExchange => Expense.Value.Currency != Income.Value.Currency;

    public static Expression<Func<AccountTransfer, Guid>> OwnerSelector => x => x.Expense.Account.Ledger.OwnerId;

    public static AccountTransfer Transfer(
        Account source,
        Account target,
        Money value,
        DateTimeOffset date,
        string? title)
    {
        EnsureValidTransfer(source, target, value);
        return Create(source, -value, target, value, date, title);
    }

    public static AccountTransfer Exchange(
        Account source,
        Account target,
        Money sell,
        Money buy,
        DateTimeOffset date,
        string? title)
    {
        EnsureValidExchange(sell, buy);
        return Create(source, -sell, target, buy, date, title);
    }

    public void UpdateTransfer(
        Account source,
        Account target,
        Money value,
        DateTimeOffset date,
        string? title)
    {
        EnsureValidTransfer(source, target, value);
        Set(source, -value, target, value, date, title);
    }

    public void UpdateExchange(
        Account source,
        Account target,
        Money sell,
        Money buy,
        DateTimeOffset date,
        string? title)
    {
        EnsureValidExchange(sell, buy);
        Set(source, -sell, target, buy, date, title);
    }

    public void EnsureNotLocked()
    {
        Expense.EnsureNotLocked();
        Income.EnsureNotLocked();
    }

    private static void EnsureValidTransfer(Account source, Account target, Money value)
    {
        if (value.Amount <= 0)
        {
            throw new DomainException("Transfer value must be positive.");
        }
        if (source.Id == target.Id)
        {
            throw new DomainException("Transfer target account must be different from the source account.");
        }
    }

    private static void EnsureValidExchange(Money sell, Money buy)
    {
        if (sell.Amount <= 0 || buy.Amount <= 0)
        {
            throw new DomainException("Exchange sell and buy values must be positive.");
        }
        if (sell.Currency == buy.Currency)
        {
            throw new DomainException("Buy and sell values cannot have the same currency.");
        }
    }

    private static void EnsureSameLedger(Account source, Account target)
    {
        if (source.LedgerId != target.LedgerId)
        {
            throw new DomainException("Transfer target account must belong to the same ledger as the source account.");
        }
    }

    private void Set(
        Account expenseAccount,
        Money expenseValue,
        Account incomeAccount,
        Money incomeValue,
        DateTimeOffset date,
        string? title)
    {
        if (Expense is null || Income is null)
        {
            throw new InvalidOperationException($"Transactions of transfer {Id} are not loaded.");
        }
        EnsureSameLedger(expenseAccount, incomeAccount);
        if (expenseAccount.LedgerId != Expense.Account.LedgerId)
        {
            throw new DomainException("Transfer accounts must belong to the same ledger as the current accounts.");
        }
        EnsureNotLocked();

        Expense.Set(expenseAccount, expenseValue, date, title: null);
        Income.Set(incomeAccount, incomeValue, date, title);
    }

    private static AccountTransfer Create(
        Account expenseAccount,
        Money expenseValue,
        Account incomeAccount,
        Money incomeValue,
        DateTimeOffset date,
        string? title)
    {
        EnsureSameLedger(expenseAccount, incomeAccount);

        var expense = AccountTransaction.Create(expenseAccount, expenseValue, date, title: null);
        var income = AccountTransaction.Create(incomeAccount, incomeValue, date, title);

        return new AccountTransfer
        {
            ExpenseId = expense.Id,
            IncomeId = income.Id,
            Expense = expense,
            Income = income,
        };
    }
}
