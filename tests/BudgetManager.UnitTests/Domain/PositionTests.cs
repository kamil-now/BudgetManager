using BudgetManager.Domain;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Models;
using Shouldly;

namespace BudgetManager.UnitTests.Domain;

public class PositionTests
{
    private static readonly DateTimeOffset Opened = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Closed = new(2026, 3, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly Money Opening = new(100, "EUR");

    private readonly Budget _budget = NewBudget();

    private Account Account => _budget.Accounts.Single();
    private Fund Fund => _budget.Funds.Single();

    [Fact]
    public void Create_WhenFundOfAnotherBudget_ShouldThrow()
    {
        // Act & Assert
        var ex = Should.Throw<DomainException>(() => Position.Create(Account, NewBudget().Funds.Single(), "Bond", Opened, Opening));
        ex.Message.ShouldBe("Fund must belong to the account's budget.");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Create_WhenOpeningValueIsNotPositive_ShouldThrow(decimal value)
    {
        // Act & Assert
        var ex = Should.Throw<DomainException>(() => Position.Create(Account, Fund, "Bond", Opened, new Money(value, "EUR")));
        ex.Message.ShouldBe("Opening value must be greater than zero.");
    }

    [Fact]
    public void Close_WhenTaxSet_ShouldBookFullGain()
    {
        // Arrange
        var position = NewPosition();
        position.Update(Account, Fund, "Bond", Opened, Opening, null, 19, null);

        // Act
        position.Close(Closed, 130);

        // Assert
        position.Result.ShouldNotBeNull().Value.ShouldBe(new Money(30, "EUR"));
    }

    [Fact]
    public void Close_WhenBeforeOpening_ShouldThrow()
    {
        // Arrange
        var position = NewPosition();

        // Act & Assert
        var ex = Should.Throw<DomainException>(() => position.Close(Opened.AddDays(-1), 130));
        ex.Message.ShouldBe("Closing date cannot be before the opening date.");
    }

    [Fact]
    public void Close_WhenValueIsNegative_ShouldThrow()
    {
        // Arrange
        var position = NewPosition();

        // Act & Assert
        var ex = Should.Throw<DomainException>(() => position.Close(Closed, -1));
        ex.Message.ShouldBe("Investment value cannot be negative.");
    }

    [Fact]
    public void Update_WhenValueUnchanged_ShouldKeepValueDate()
    {
        // Arrange
        var position = NewPosition();
        position.Close(Closed, 120);
        position.Reopen();

        // Act
        position.Update(Account, Fund, "Shares", Opened, Opening, 120, null, null);

        // Assert
        position.LastValueDate.ShouldBe(Closed);
    }

    [Fact]
    public void Update_WhenValueCleared_ShouldClearValueDate()
    {
        // Arrange
        var position = NewPosition();
        position.Update(Account, Fund, "Bond", Opened, Opening, 120, null, null);

        // Act
        position.Update(Account, Fund, "Bond", Opened, Opening, null, null, null);

        // Assert
        (position.LastValue, position.LastValueDate).ShouldBe((null, null));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    public void Update_WhenTaxOutOfRange_ShouldThrow(decimal tax)
    {
        // Arrange
        var position = NewPosition();

        // Act & Assert
        var ex = Should.Throw<DomainException>(() => position.Update(Account, Fund, "Bond", Opened, Opening, null, tax, null));
        ex.Message.ShouldBe("Tax percent must be between 0 and 100.");
    }

    [Fact]
    public void Update_WhenOpen_And_ClosingDateSet_ShouldThrow()
    {
        // Arrange
        var position = NewPosition();

        // Act & Assert
        var ex = Should.Throw<DomainException>(() => position.Update(Account, Fund, "Bond", Opened, Opening, null, null, Closed));
        ex.Message.ShouldBe("Only a closed investment has a closing date.");
    }

    [Fact]
    public void Update_WhenClosed_And_ClosingDateMissing_ShouldThrow()
    {
        // Arrange
        var position = NewPosition();
        position.Close(Closed, 120);

        // Act & Assert
        var ex = Should.Throw<DomainException>(() => position.Update(Account, Fund, "Bond", Opened, Opening, 120, null, null));
        ex.Message.ShouldBe("A closed investment needs a closing value and date.");
    }

    private Position NewPosition() => Position.Create(Account, Fund, "Bond", Opened, Opening);

    private static Budget NewBudget() => Budget.Create(Guid.NewGuid(), "Budget", [("Cash", new Money(100, "EUR"))], ["Food"]);
}
