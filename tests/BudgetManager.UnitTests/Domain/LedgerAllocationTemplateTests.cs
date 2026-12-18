using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Enums;
using BudgetManager.Domain.Models;
using Shouldly;

namespace BudgetManager.UnitTests.Domain;

public class LedgerAllocationTemplateTests
{
    private static readonly Guid FundA = Guid.NewGuid();
    private static readonly Guid FundB = Guid.NewGuid();

    [Fact]
    public void Create_ShouldAddALinePerGivenLine()
    {
        // Act
        var template = NewTemplate(
            new AllocationRule(FundA, 0, AllocationType.Fixed, 100),
            new AllocationRule(FundB, 1, AllocationType.Percent, 50));

        // Assert
        template.ToRules().ShouldBe([
            new AllocationRule(FundA, 0, AllocationType.Fixed, 100),
            new AllocationRule(FundB, 1, AllocationType.Percent, 50)]);
        template.Lines.ShouldAllBe(x => x.LedgerAllocationTemplateId == template.Id);
    }

    [Fact]
    public void ReplaceLines_WhenCalled_ShouldReplaceEveryLine()
    {
        // Arrange
        var template = NewTemplate(new AllocationRule(FundA, 0, AllocationType.Fixed, 100));
        var line = template.Lines.Single();

        // Act
        template.ReplaceLines([new AllocationRule(FundB, 0, AllocationType.Percent, 20)]);

        // Assert
        template.Lines.ShouldHaveSingleItem().ShouldNotBeSameAs(line);
        template.UpdatedAt.ShouldNotBeNull();
    }

    [Fact]
    public void ToRules_ShouldReturnRulesInSequenceOrder()
    {
        // Arrange
        var template = NewTemplate(
            new AllocationRule(FundA, 1, AllocationType.Fixed, 100),
            new AllocationRule(FundB, 0, AllocationType.Percent, 10));

        // Act
        var rules = template.ToRules();

        // Assert
        rules.ShouldBe([
            new AllocationRule(FundB, 0, AllocationType.Percent, 10),
            new AllocationRule(FundA, 1, AllocationType.Fixed, 100)]);
    }

    [Fact]
    public void MinimumAmount_WhenFixedStepFollowsPercentStep_ShouldBeTheSmallestAmountFundingIt()
    {
        // Arrange
        var template = NewTemplate(
            new AllocationRule(FundA, 0, AllocationType.Percent, 50),
            new AllocationRule(FundB, 1, AllocationType.Fixed, 100));

        // Act
        var minimum = template.MinimumAmount();

        // Assert
        minimum.ShouldBe(199.99m);
    }

    [Fact]
    public void LineCreate_WhenTypeIsRemainder_ShouldCreateLineWithoutAmountOrPercent()
    {
        // Arrange
        var line = new AllocationRule(FundA, 2, AllocationType.Remainder, 10);

        // Act
        var result = LedgerAllocationTemplateLine.Create(Guid.NewGuid(), line);

        // Assert
        result.ShouldSatisfyAllConditions(
            x => x.Type.ShouldBe(AllocationType.Remainder),
            x => x.Amount.ShouldBeNull(),
            x => x.Percent.ShouldBeNull(),
            x => x.ToRule().ShouldBe(new AllocationRule(FundA, 2, AllocationType.Remainder, 0)));
    }

    [Fact]
    public void LineCreate_ShouldTargetTheFundOfTheLine()
    {
        // Arrange
        var line = new AllocationRule(FundB, 0, AllocationType.Fixed, 10);

        // Act
        var result = LedgerAllocationTemplateLine.Create(Guid.NewGuid(), line);

        // Assert
        result.FundId.ShouldBe(FundB);
    }

    private static LedgerAllocationTemplate NewTemplate(params AllocationRule[] lines)
        => LedgerAllocationTemplate.Create(Guid.NewGuid(), "Template", lines);
}
