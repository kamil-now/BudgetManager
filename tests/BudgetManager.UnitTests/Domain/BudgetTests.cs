using BudgetManager.Domain.Entities;
using Shouldly;

namespace BudgetManager.UnitTests.Domain;

public class BudgetTests
{
    [Fact]
    public void AddFund_ShouldAddFundToBudgetAndReturnIt()
    {
        // Arrange
        var budget = NewBudget();

        // Act
        var result = budget.AddFund("Fund");

        // Assert
        var fund = budget.Funds.ShouldHaveSingleItem();
        fund.ShouldBeSameAs(result);
        fund.ShouldSatisfyAllConditions(
            x => x.BudgetId.ShouldBe(budget.Id),
            x => x.Name.ShouldBe("Fund"));
    }

    [Fact]
    public void AddFund_WhenBudgetHasFunds_ShouldPlaceItAfterThem()
    {
        // Arrange
        var budget = NewBudget();
        budget.AddFund("First");
        budget.AddFund("Second");

        // Act
        var result = budget.AddFund("Third");

        // Assert
        result.Sequence.ShouldBe(2);
    }

    private static Budget NewBudget() => new() { LedgerId = Guid.NewGuid(), Name = "Budget" };
}
