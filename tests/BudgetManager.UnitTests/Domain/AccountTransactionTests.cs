using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Models;
using Shouldly;

namespace BudgetManager.UnitTests.Domain;

public class AccountTransactionTests
{
    private static readonly DateTimeOffset Date = new(2026, 3, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Update_WhenTransactionIsInitialBalance_And_DateChanges_ShouldThrowInvalidOperationException()
    {
        // Arrange
        var accountId = Guid.NewGuid();
        var initial = AccountTransaction.CreateInitialBalance(accountId, new Money(100, "EUR"));

        // Act & Assert
        Should.Throw<InvalidOperationException>(() => initial.Update(accountId, new Money(100, "EUR"), Date, "Initial balance", null));
    }

    [Fact]
    public void Update_WhenTransactionIsInitialBalance_And_DateStays_ShouldUpdateAmount()
    {
        // Arrange
        var accountId = Guid.NewGuid();
        var initial = AccountTransaction.CreateInitialBalance(accountId, new Money(100, "EUR"));

        // Act
        initial.Update(accountId, new Money(150, "EUR"), default, "Initial balance", null);

        // Assert
        initial.Value.ShouldBe(new Money(150, "EUR"));
    }

    [Fact]
    public void Update_WhenTransactionIsRegular_And_DateChanges_ShouldUpdateDate()
    {
        // Arrange
        var accountId = Guid.NewGuid();
        var transaction = AccountTransaction.Create(accountId, new Money(100, "EUR"), default, "Salary");

        // Act
        transaction.Update(accountId, new Money(100, "EUR"), Date, "Salary", null);

        // Assert
        transaction.Date.ShouldBe(Date);
    }

    [Fact]
    public void Create_WhenExpenseIsPaidFromFund_ShouldKeepTheFund()
    {
        // Arrange
        var fundId = Guid.NewGuid();

        // Act
        var expense = AccountTransaction.Create(Guid.NewGuid(), new Money(-25, "EUR"), Date, "Groceries", fundId);

        // Assert
        expense.FundId.ShouldBe(fundId);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(25)]
    public void Create_WhenIncomeIsPaidFromFund_ShouldThrowInvalidOperationException(decimal amount)
    {
        // Act & Assert
        Should.Throw<InvalidOperationException>(() =>
            AccountTransaction.Create(Guid.NewGuid(), new Money(amount, "EUR"), Date, "Salary", Guid.NewGuid()));
    }

    [Fact]
    public void CreateInitialBalance_WhenCalled_ShouldBeInitial()
    {
        // Act
        var initial = AccountTransaction.CreateInitialBalance(Guid.NewGuid(), new Money(100, "EUR"));

        // Assert
        initial.IsInitial.ShouldBeTrue();
    }

    [Fact]
    public void Update_WhenInitialBalanceIsPaidFromFund_ShouldThrowInvalidOperationException()
    {
        // Arrange
        var accountId = Guid.NewGuid();
        var initial = AccountTransaction.CreateInitialBalance(accountId, new Money(-100, "EUR"));

        // Act & Assert
        Should.Throw<InvalidOperationException>(() => initial.Update(accountId, new Money(-100, "EUR"), default, "Initial balance", Guid.NewGuid()));
    }

    [Fact]
    public void Update_WhenFundIsLeftOut_ShouldClearIt()
    {
        // Arrange
        var accountId = Guid.NewGuid();
        var expense = AccountTransaction.Create(accountId, new Money(-25, "EUR"), Date, "Groceries", Guid.NewGuid());

        // Act
        expense.Update(accountId, new Money(-25, "EUR"), Date, "Groceries", null);

        // Assert
        expense.FundId.ShouldBeNull();
    }
}
