using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Enums;
using BudgetManager.Domain.Models;
using Shouldly;

namespace BudgetManager.UnitTests.Domain;

public class AllocationStepTests
{
    private static readonly Guid AllocationId = Guid.NewGuid();
    private static readonly Guid FundId = Guid.NewGuid();

    [Fact]
    public void Create_WhenTypeIsRemainder_ShouldHaveNoValue()
    {
        // Act
        var step = AllocationStep.Create(AllocationId, new AllocationRule(FundId, 2, AllocationType.Remainder, 10));

        // Assert
        step.ShouldSatisfyAllConditions(
            x => x.AllocationId.ShouldBe(AllocationId),
            x => x.FundId.ShouldBe(FundId),
            x => x.Sequence.ShouldBe(2),
            x => x.Value.ShouldBeNull());
    }

    [Theory]
    [InlineData(AllocationType.Fixed, 25.5)]
    [InlineData(AllocationType.Percent, 12.5)]
    public void Create_WhenTypeIsFixedOrPercent_ShouldKeepTheValue(AllocationType type, double value)
    {
        // Act
        var step = AllocationStep.Create(AllocationId, new AllocationRule(FundId, 0, type, (decimal)value));

        // Assert
        step.ShouldSatisfyAllConditions(
            x => x.Type.ShouldBe(type),
            x => x.Value.ShouldBe((decimal)value));
    }
}
