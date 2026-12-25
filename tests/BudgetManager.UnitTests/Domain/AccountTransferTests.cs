using BudgetManager.Domain;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Models;
using Shouldly;

namespace BudgetManager.UnitTests.Domain;

public class AccountTransferTests
{
    private static readonly DateTimeOffset Date = new(2026, 3, 1, 0, 0, 0, TimeSpan.Zero);

    private readonly Account source;
    private readonly Account target;
    private readonly Account otherLedgerAccount;
    private readonly Account otherLedgerTarget;

    public AccountTransferTests()
    {
        var ledger = Ledger.Create(Guid.NewGuid(), "Ledger", [("Source", new Money(100, "PLN")), ("Target", new Money(0, "PLN"))], []);
        source = ledger.Accounts.First();
        target = ledger.Accounts.Last();
        var otherLedger = Ledger.Create(Guid.NewGuid(), "Other ledger", [("Other", new Money(0, "PLN")), ("Other target", new Money(0, "PLN"))], []);
        otherLedgerAccount = otherLedger.Accounts.First();
        otherLedgerTarget = otherLedger.Accounts.Last();
    }

    [Fact]
    public void Transfer_WhenCalled_ShouldCreateOppositeTransactions()
    {
        // Act
        var transfer = AccountTransfer.Transfer(source, target, new(100, "PLN"), Date, "title");

        // Assert
        transfer.ShouldSatisfyAllConditions(
            x => x.Expense.AccountId.ShouldBe(source.Id),
            x => x.Expense.Value.ShouldBe(new Money(-100, "PLN")),
            x => x.Expense.Title.ShouldBeNull(),
            x => x.Income.AccountId.ShouldBe(target.Id),
            x => x.Income.Value.ShouldBe(new Money(100, "PLN")),
            x => x.Income.Title.ShouldBe("title"),
            x => x.IsExchange.ShouldBeFalse());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-100)]
    public void Transfer_WhenValueIsNotPositive_ShouldThrowDomainException(decimal amount)
    {
        // Act & Assert
        var ex = Should.Throw<DomainException>(() => AccountTransfer.Transfer(source, target, new(amount, "PLN"), Date, null));
        ex.Message.ShouldBe("Transfer value must be positive.");
    }

    [Fact]
    public void Transfer_WhenAccountsAreTheSame_ShouldThrowDomainException()
    {
        // Act & Assert
        var ex = Should.Throw<DomainException>(() => AccountTransfer.Transfer(source, source, new(100, "PLN"), Date, null));
        ex.Message.ShouldBe("Transfer target account must be different from the source account.");
    }

    [Fact]
    public void Transfer_WhenAccountsAreInDifferentLedgers_ShouldThrowDomainException()
    {
        // Act & Assert
        var ex = Should.Throw<DomainException>(() => AccountTransfer.Transfer(source, otherLedgerAccount, new(100, "PLN"), Date, null));
        ex.Message.ShouldBe("Transfer target account must belong to the same ledger as the source account.");
    }

    [Fact]
    public void Exchange_WhenAccountsAreInDifferentLedgers_ShouldThrowDomainException()
    {
        // Act & Assert
        var ex = Should.Throw<DomainException>(() => AccountTransfer.Exchange(source, otherLedgerAccount, new(100, "USD"), new(90, "EUR"), Date, null));
        ex.Message.ShouldBe("Transfer target account must belong to the same ledger as the source account.");
    }

    [Fact]
    public void Exchange_WhenAccountsAreTheSame_ShouldCreateTransactionsInBothCurrencies()
    {
        // Act
        var transfer = AccountTransfer.Exchange(source, source, new(100, "USD"), new(90, "EUR"), Date, null);

        // Assert
        transfer.ShouldSatisfyAllConditions(
            x => x.Expense.Value.ShouldBe(new Money(-100, "USD")),
            x => x.Income.Value.ShouldBe(new Money(90, "EUR")),
            x => x.IsExchange.ShouldBeTrue());
    }

    [Theory]
    [InlineData(0, 90)]
    [InlineData(100, -90)]
    public void Exchange_WhenValueIsNotPositive_ShouldThrowDomainException(decimal sell, decimal buy)
    {
        // Act & Assert
        var ex = Should.Throw<DomainException>(() => AccountTransfer.Exchange(source, target, new(sell, "USD"), new(buy, "EUR"), Date, null));
        ex.Message.ShouldBe("Exchange sell and buy values must be positive.");
    }

    [Fact]
    public void Exchange_WhenCurrenciesAreTheSame_ShouldThrowDomainException()
    {
        // Act & Assert
        var ex = Should.Throw<DomainException>(() => AccountTransfer.Exchange(source, target, new(100, "PLN"), new(90, "PLN"), Date, null));
        ex.Message.ShouldBe("Buy and sell values cannot have the same currency.");
    }

    [Fact]
    public void UpdateTransfer_WhenCalled_ShouldUpdateBothTransactions()
    {
        // Arrange
        var transfer = AccountTransfer.Transfer(source, target, new(100, "PLN"), Date, null);
        var newDate = Date.AddDays(-1);

        // Act
        transfer.UpdateTransfer(target, source, new(50, "EUR"), newDate, "title");

        // Assert
        transfer.ShouldSatisfyAllConditions(
            x => x.Expense.AccountId.ShouldBe(target.Id),
            x => x.Expense.Value.ShouldBe(new Money(-50, "EUR")),
            x => x.Expense.Date.ShouldBe(newDate),
            x => x.Expense.Title.ShouldBeNull(),
            x => x.Income.AccountId.ShouldBe(source.Id),
            x => x.Income.Value.ShouldBe(new Money(50, "EUR")),
            x => x.Income.Date.ShouldBe(newDate),
            x => x.Income.Title.ShouldBe("title"));
    }

    [Fact]
    public void UpdateTransfer_WhenTargetIsInAnotherLedger_ShouldThrowDomainException()
    {
        // Arrange
        var transfer = AccountTransfer.Transfer(source, target, new(100, "PLN"), Date, null);

        // Act & Assert
        var ex = Should.Throw<DomainException>(() => transfer.UpdateTransfer(source, otherLedgerAccount, new(100, "PLN"), Date, null));
        ex.Message.ShouldBe("Transfer target account must belong to the same ledger as the source account.");
    }

    [Fact]
    public void UpdateTransfer_WhenBothAccountsAreInAnotherLedger_ShouldThrowDomainException()
    {
        // Arrange
        var transfer = AccountTransfer.Transfer(source, target, new(100, "PLN"), Date, null);

        // Act & Assert
        var ex = Should.Throw<DomainException>(() => transfer.UpdateTransfer(otherLedgerAccount, otherLedgerTarget, new(100, "PLN"), Date, null));
        ex.Message.ShouldBe("Transfer accounts must belong to the same ledger as the current accounts.");
    }

    [Fact]
    public void UpdateExchange_WhenBothAccountsAreInAnotherLedger_ShouldThrowDomainException()
    {
        // Arrange
        var transfer = AccountTransfer.Exchange(source, target, new(100, "USD"), new(90, "EUR"), Date, null);

        // Act & Assert
        var ex = Should.Throw<DomainException>(() => transfer.UpdateExchange(otherLedgerAccount, otherLedgerTarget, new(100, "USD"), new(90, "EUR"), Date, null));
        ex.Message.ShouldBe("Transfer accounts must belong to the same ledger as the current accounts.");
    }

    [Fact]
    public void UpdateExchange_WhenTargetIsInAnotherLedger_ShouldThrowDomainException()
    {
        // Arrange
        var transfer = AccountTransfer.Exchange(source, target, new(100, "USD"), new(90, "EUR"), Date, null);

        // Act & Assert
        var ex = Should.Throw<DomainException>(() => transfer.UpdateExchange(source, otherLedgerAccount, new(100, "USD"), new(90, "EUR"), Date, null));
        ex.Message.ShouldBe("Transfer target account must belong to the same ledger as the source account.");
    }
}
