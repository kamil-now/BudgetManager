using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Models;
using Shouldly;

namespace BudgetManager.UnitTests.Domain;

public class FundTransactionTests
{
    private static readonly Guid FundId = Guid.NewGuid();
    private static readonly DateTimeOffset Date = new(2026, 3, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Allocate_WhenSourceIsAllocation_ShouldTakeDateOfAllocationAndLinkIt()
    {
        // Arrange
        var allocation = Allocation.Create(Guid.NewGuid(), new Money(0, "EUR"), Date, []);

        // Act
        var transaction = FundTransaction.Allocate(FundId, new Money(40, "EUR"), allocation);

        // Assert
        transaction.ShouldSatisfyAllConditions(
            x => x.FundId.ShouldBe(FundId),
            x => x.Value.ShouldBe(new Money(40, "EUR")),
            x => x.Date.ShouldBe(Date),
            x => x.AllocationId.ShouldBe(allocation.Id));
    }
}
