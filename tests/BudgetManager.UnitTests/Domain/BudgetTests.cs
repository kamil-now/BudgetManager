using BudgetManager.Domain;
using BudgetManager.Domain.Entities;
using Shouldly;

namespace BudgetManager.UnitTests.Domain;

public class BudgetTests
{
    [Fact]
    public void AddFund_WhenBudgetHasFunds_ShouldPlaceItAfterThem()
    {
        // Arrange
        var budget = NewBudget("First", "Second");

        // Act
        var result = budget.AddFund("Third");

        // Assert
        result.ShouldSatisfyAllConditions(
            x => x.ShouldBeSameAs(budget.Funds.Last()),
            x => x.BudgetId.ShouldBe(budget.Id),
            x => x.Name.ShouldBe("Third"),
            x => x.Sequence.ShouldBe(2));
    }

    [Fact]
    public void AddFund_WhenNameIsTaken_ShouldThrowDomainException()
    {
        // Arrange
        var budget = NewBudget("Food");

        // Act & Assert
        var ex = Should.Throw<DomainException>(() => budget.AddFund("Food"));
        ex.Message.ShouldBe("Fund names in a budget must be unique.");
    }

    [Fact]
    public void ReplaceFunds_WhenFundIsLeftOut_ShouldReturnIt()
    {
        // Arrange
        var budget = NewBudget("Food", "Rent");
        var food = budget.Funds.Single(x => x.Name == "Food");
        var rent = budget.Funds.Single(x => x.Name == "Rent");

        // Act
        var removed = budget.ReplaceFunds([(food.Id, "Groceries", false)]);

        // Assert
        removed.ShouldBe([rent]);
    }

    [Fact]
    public void ReplaceFunds_WhenFundIsListedTwice_ShouldThrowDomainException()
    {
        // Arrange
        var budget = NewBudget("Food");
        var food = budget.Funds.Single();

        // Act & Assert
        var ex = Should.Throw<DomainException>(() => budget.ReplaceFunds([(food.Id, "Food", false), (food.Id, "Groceries", false)]));
        ex.Message.ShouldBe("A fund cannot be listed more than once.");
    }

    [Fact]
    public void ReplaceFunds_WhenFundIsUnknown_ShouldThrowDomainException()
    {
        // Arrange
        var budget = NewBudget("Food");
        var unknownId = Guid.NewGuid();

        // Act & Assert
        var ex = Should.Throw<DomainException>(() => budget.ReplaceFunds([(unknownId, "Rent", false)]));
        ex.Message.ShouldBe($"Fund {unknownId} is not a fund of budget {budget.Id}.");
    }

    [Fact]
    public void ReplaceFunds_WhenFundStaysArchived_And_NameChanges_ShouldThrowDomainException()
    {
        // Arrange
        var budget = NewBudget("Food");
        var food = budget.Funds.Single();
        budget.ReplaceFunds([(food.Id, "Food", true)]);

        // Act & Assert
        var ex = Should.Throw<DomainException>(() => budget.ReplaceFunds([(food.Id, "Groceries", true)]));
        ex.Message.ShouldBe("This operation is not allowed on an archived fund.");
    }

    [Fact]
    public void ReplaceFunds_WhenFundStaysArchived_And_NameIsTheSame_ShouldKeepIt()
    {
        // Arrange
        var budget = NewBudget("Food");
        var food = budget.Funds.Single();
        budget.ReplaceFunds([(food.Id, "Food", true)]);

        // Act
        budget.ReplaceFunds([(food.Id, "Food", true)]);

        // Assert
        food.IsArchived.ShouldBeTrue();
    }

    [Fact]
    public void ReplaceFunds_WhenArchivedFundIsRestored_And_NameChanges_ShouldRestoreIt_And_RenameIt()
    {
        // Arrange
        var budget = NewBudget("Food");
        var food = budget.Funds.Single();
        budget.ReplaceFunds([(food.Id, "Food", true)]);

        // Act
        budget.ReplaceFunds([(food.Id, "Groceries", false)]);

        // Assert
        food.ShouldSatisfyAllConditions(
            x => x.IsArchived.ShouldBeFalse(),
            x => x.Name.ShouldBe("Groceries"));
    }

    private static Budget NewBudget(params string[] fundNames)
        => Ledger.Create(Guid.NewGuid(), "Ledger", [], [("Budget", fundNames)]).Budgets.Single();
}
