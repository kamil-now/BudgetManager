using BudgetManager.Domain;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Models;
using Shouldly;

namespace BudgetManager.UnitTests.Domain;

public class AccountTransactionTests
{
    private static readonly DateTimeOffset Date = new(2026, 3, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly Money Salary = new(100, "EUR");

    [Fact]
    public void Create_WhenAmountIsZero_ShouldThrowDomainException()
    {
        // Arrange
        var account = NewAccount();

        // Act & Assert
        var ex = Should.Throw<DomainException>(() => AccountTransaction.Create(account, new Money(0, "EUR"), Date, "Nothing"));
        ex.Message.ShouldBe("Transaction amount cannot be zero.");
    }

    [Fact]
    public void Create_WhenIncomeIsPaidFromFund_ShouldThrowDomainException()
    {
        // Arrange
        var budget = Budget.Create(Guid.NewGuid(), "Budget", [("Cash", Salary)], ["Food"]);
        var fund = budget.Funds.Single();

        // Act & Assert
        var ex = Should.Throw<DomainException>(() => AccountTransaction.Create(budget.Accounts.Single(), Salary, Date, "Salary", fund));
        ex.Message.ShouldBe("Only an expense can be paid from a fund.");
    }

    [Theory]
    [InlineData(100)]
    [InlineData(-25)]
    public void Create_WhenAccountIsArchived_ShouldThrowDomainException(decimal amount)
    {
        // Arrange
        var account = NewArchivedAccount();

        // Act & Assert
        var ex = Should.Throw<DomainException>(() => AccountTransaction.Create(account, new Money(amount, "EUR"), Date, "Salary"));
        ex.Message.ShouldBe("This operation is not allowed on an archived account.");
    }

    [Fact]
    public void Update_WhenTransactionIsRegular_And_DateChanges_ShouldUpdateDate()
    {
        // Arrange
        var account = NewAccount();
        var transaction = AccountTransaction.Create(account, Salary, default, "Salary");

        // Act
        transaction.Update(account, Salary, Date, "Salary", null);

        // Assert
        transaction.Date.ShouldBe(Date);
    }

    [Fact]
    public void Update_WhenAccountIsInAnotherBudget_ShouldThrowDomainException()
    {
        // Arrange
        var transaction = AccountTransaction.Create(NewAccount(), Salary, Date, "Salary");

        // Act & Assert
        var ex = Should.Throw<DomainException>(() => transaction.Update(NewAccount(), Salary, Date, "Salary", null));
        ex.Message.ShouldBe("Transaction target account must belong to the same budget as the current account.");
    }

    [Fact]
    public void Update_WhenAccountWasArchived_And_OnlyTitleChanges_ShouldThrowDomainException()
    {
        // Arrange
        var budget = Budget.Create(Guid.NewGuid(), "Budget", [("Cash", new Money(100, "EUR"))], []);
        var account = budget.Accounts.Single();
        var transaction = AccountTransaction.Create(account, Salary, Date, "Salary");
        budget.UpdateAccount(account, account.Name, isArchived: true);

        // Act & Assert
        var ex = Should.Throw<DomainException>(() => transaction.Update(account, Salary, Date, "Bonus", null));
        ex.Message.ShouldBe("This operation is not allowed on an archived account.");
    }

    [Fact]
    public void Update_WhenNewAccountIsArchived_ShouldThrowDomainException()
    {
        // Arrange
        var budget = Budget.Create(Guid.NewGuid(), "Budget", [("Cash", new Money(100, "EUR")), ("Bank", new Money(100, "EUR"))], []);
        var account = budget.Accounts.First();
        var archived = budget.Accounts.Last();
        var transaction = AccountTransaction.Create(account, Salary, Date, "Salary");
        budget.UpdateAccount(archived, archived.Name, isArchived: true);

        // Act & Assert
        var ex = Should.Throw<DomainException>(() => transaction.Update(archived, Salary, Date, "Salary", null));
        ex.Message.ShouldBe("This operation is not allowed on an archived account.");
    }

    [Fact]
    public void Update_WhenTransactionIsInitialBalance_ShouldThrowDomainException()
    {
        // Arrange
        var account = NewAccount();
        var initial = account.Transactions.Single();

        // Act & Assert
        var ex = Should.Throw<DomainException>(() => initial.Update(account, initial.Value, initial.Date, initial.Title, null));
        ex.Message.ShouldBe("Initial balance cannot be changed as an income or an expense.");
    }

    [Fact]
    public void UpdateInitialBalance_WhenTransactionIsRegular_ShouldThrowDomainException()
    {
        // Arrange
        var transaction = AccountTransaction.Create(NewAccount(), Salary, Date, "Salary");

        // Act & Assert
        var ex = Should.Throw<DomainException>(() => transaction.UpdateInitialBalance(Salary, "Salary"));
        ex.Message.ShouldBe("Transaction is not an initial balance.");
    }

    [Fact]
    public void RestoreInitialBalance_WhenAmountIsZero_ShouldCreateInitialTransaction()
    {
        // Arrange
        var account = NewAccount();

        // Act
        var transaction = AccountTransaction.RestoreInitialBalance(account, new Money(0, "EUR"), "Opening");

        // Assert
        transaction.ShouldSatisfyAllConditions(
            x => x.AccountId.ShouldBe(account.Id),
            x => x.IsInitial.ShouldBeTrue(),
            x => x.Value.ShouldBe(new Money(0, "EUR")),
            x => x.Title.ShouldBe("Opening"));
    }

    [Fact]
    public void Create_WhenAnExpenseIsLinkedToAPosition_ShouldThrowDomainException()
    {
        // Arrange
        var budget = Budget.Create(Guid.NewGuid(), "Budget", [("Cash", Salary)], ["Food"]);
        var account = budget.Accounts.Single();
        var position = Position.Create(account, budget.Funds.Single(), "Bond", Date, Salary);

        // Act & Assert
        var ex = Should.Throw<DomainException>(() => AccountTransaction.Create(account, -Salary, Date, "Fee", position: position));
        ex.Message.ShouldBe("Only an income can be a payout of an investment.");
    }

    private static Account NewAccount()
        => Budget.Create(Guid.NewGuid(), "Budget", [("Cash", new Money(100, "EUR"))], []).Accounts.Single();

    private static Account NewArchivedAccount()
    {
        var budget = Budget.Create(Guid.NewGuid(), "Budget", [("Cash", new Money(100, "EUR"))], []);
        var account = budget.Accounts.Single();
        budget.UpdateAccount(account, account.Name, isArchived: true);
        return account;
    }
}
