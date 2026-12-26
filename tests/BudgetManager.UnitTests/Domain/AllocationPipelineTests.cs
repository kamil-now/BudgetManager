using BudgetManager.Application.Models;
using BudgetManager.Domain;
using BudgetManager.Domain.Enums;
using BudgetManager.Domain.Models;
using Shouldly;

namespace BudgetManager.UnitTests.Domain;

public class AllocationPipelineTests
{
    private static readonly Guid FundA = Guid.Parse("a1a1a1a1-0000-0000-0000-000000000001");
    private static readonly Guid FundB = Guid.Parse("b2b2b2b2-0000-0000-0000-000000000002");
    private static readonly Guid FundC = Guid.Parse("c3c3c3c3-0000-0000-0000-000000000003");

    private const string InvalidPercents = "Percent steps in a row share what was left before them, so together they cannot take more than 100%.";
    private const string AboveMaximum = "The steps need more than the maximum amount to fund every fixed step.";

    public sealed class InvalidSteps : TheoryData<AllocationStepDTO[], string>
    {
        public InvalidSteps()
        {
            var fixedStep = new AllocationStepDTO(FundA, 0, AllocationStepType.Fixed, 100);
            var percentStep = new AllocationStepDTO(FundB, 1, AllocationStepType.Percent, 10);
            var remainder = new AllocationStepDTO(FundB, 9, AllocationStepType.Remainder, null);
            const string invalidValue = "A fixed or percent allocation step needs a value and the remainder step cannot have one.";
            const string invalidRemainder = "The last step, and only the last step, is the remainder.";
            const string invalidTakingBack = "Allocation steps that take money out of a fund can only be combined with fixed amounts.";

            Add([], "Allocation steps cannot be empty.");
            Add([fixedStep with { Value = null }, remainder], invalidValue);
            Add([percentStep with { Value = null }, remainder], invalidValue);
            Add([fixedStep, remainder with { Value = 10 }], invalidValue);
            Add([fixedStep, percentStep with { Sequence = 0 }, remainder], "Allocation steps must have unique sequences.");
            Add([fixedStep with { Value = -40 }, percentStep], invalidTakingBack);
            Add([fixedStep with { Value = -40 }, remainder], invalidTakingBack);
            Add([percentStep with { Value = -10 }, remainder], invalidTakingBack);
            Add([fixedStep], invalidRemainder);
            Add([remainder with { Sequence = 0 }, fixedStep with { Sequence = 1 }], invalidRemainder);
            Add([remainder with { Sequence = 0 }, remainder with { Sequence = 1 }], invalidRemainder);
            Add([percentStep with { Value = 100.01m }, remainder], InvalidPercents);
            Add([percentStep with { Sequence = 0, Value = 60 }, percentStep with { Value = 60 }, remainder], InvalidPercents);
            Add([percentStep with { Sequence = 0, Value = 50 }, fixedStep with { Sequence = 1, Value = Constants.MaxMoneyAmount }, remainder], AboveMaximum);
            Add([percentStep with { Sequence = 0, Value = 100 }, fixedStep with { Sequence = 1, Value = 1 }, remainder], AboveMaximum);
        }
    }

    [Theory]
    [ClassData(typeof(InvalidSteps))]
    public void Constructor_WhenStepsAreInvalid_ShouldThrowDomainException(AllocationStepDTO[] steps, string expectedException)
    {
        // Act & Assert
        var ex = Should.Throw<DomainException>(() => new AllocationPipeline(steps));
        ex.Message.ShouldBe(expectedException);
    }

    /// <summary>
    /// Every row of <see cref="InvalidSteps"/> but those that only lack the closing remainder or break the percent or minimum rule, which a restore keeps.
    /// </summary>
    public sealed class InvalidRestoredSteps : TheoryData<AllocationStepDTO[], string>
    {
        public InvalidRestoredSteps()
        {
            foreach (var row in new InvalidSteps().Where(x => x[0] is not AllocationStepDTO[] { Length: 1 } && (string)x[1] is not (InvalidPercents or AboveMaximum)))
            {
                Add((AllocationStepDTO[])row[0], (string)row[1]);
            }
        }
    }

    public sealed class StepsWithoutRemainder : TheoryData<AllocationStepDTO[]>
    {
        public StepsWithoutRemainder()
        {
            Add([new(FundA, 0, AllocationStepType.Fixed, 100)]);
            Add([new(FundA, 0, AllocationStepType.Fixed, 100), new(FundB, 1, AllocationStepType.Percent, 10)]);
        }
    }

    public sealed class StepsBreakingSplitRules : TheoryData<AllocationStepDTO[]>
    {
        public StepsBreakingSplitRules()
        {
            Add([new(FundA, 0, AllocationStepType.Percent, 50), new(FundB, 1, AllocationStepType.Percent, 60), new(FundC, 2, AllocationStepType.Remainder, null)]);
            Add([new(FundA, 0, AllocationStepType.Percent, 50), new(FundB, 1, AllocationStepType.Percent, 50), new(FundC, 2, AllocationStepType.Fixed, 10), new(FundA, 3, AllocationStepType.Remainder, null)]);
            Add([new(FundA, 0, AllocationStepType.Percent, 50), new(FundB, 1, AllocationStepType.Fixed, Constants.MaxMoneyAmount), new(FundC, 2, AllocationStepType.Remainder, null)]);
            Add([new(FundA, 0, AllocationStepType.Percent, 100), new(FundB, 1, AllocationStepType.Fixed, 1), new(FundC, 2, AllocationStepType.Remainder, null)]);
        }
    }

    public sealed class ValidSteps : TheoryData<AllocationStepDTO[]>
    {
        public ValidSteps()
        {
            Add([new(FundA, 0, AllocationStepType.Remainder, null)]);
            Add([new(FundA, 0, AllocationStepType.Fixed, 100), new(FundB, 1, AllocationStepType.Remainder, null)]);
            Add([new(FundA, 0, AllocationStepType.Fixed, Constants.MaxMoneyAmount), new(FundB, 1, AllocationStepType.Remainder, null)]);
            Add([new(FundA, 0, AllocationStepType.Fixed, 100), new(FundB, 1, AllocationStepType.Percent, 100), new(FundA, 2, AllocationStepType.Remainder, null)]);
            Add([new(FundA, 3, AllocationStepType.Percent, 50), new(FundB, 1, AllocationStepType.Percent, 50), new(FundA, 4, AllocationStepType.Remainder, null)]);
            Add([new(FundA, 0, AllocationStepType.Percent, 60), new(FundB, 1, AllocationStepType.Fixed, 10), new(FundA, 2, AllocationStepType.Percent, 60), new(FundB, 3, AllocationStepType.Remainder, null)]);
            Add([new(FundA, 0, AllocationStepType.Fixed, -40)]);
            Add([new(FundA, 0, AllocationStepType.Fixed, -40), new(FundB, 1, AllocationStepType.Fixed, 40)]);
        }
    }

    [Theory]
    [ClassData(typeof(ValidSteps))]
    public void Constructor_WhenStepsAreValid_ShouldKeepThemInSequenceOrder(AllocationStepDTO[] steps)
    {
        // Act
        var pipeline = new AllocationPipeline(steps);

        // Assert
        pipeline.Steps.ShouldBe(steps.OrderBy(x => x.Sequence));
    }

    [Theory]
    [ClassData(typeof(StepsWithoutRemainder))]
    public void Restore_WhenLastStepIsNotRemainder_ShouldKeepSteps(AllocationStepDTO[] steps)
    {
        // Act
        var pipeline = AllocationPipeline.Restore(steps);

        // Assert
        pipeline.Steps.ShouldBe(steps);
    }

    [Theory]
    [ClassData(typeof(StepsBreakingSplitRules))]
    public void Restore_WhenStepsBreakPercentRule_Or_MinimumRule_ShouldKeepSteps(AllocationStepDTO[] steps)
    {
        // Act
        var pipeline = AllocationPipeline.Restore(steps);

        // Assert
        pipeline.Steps.ShouldBe(steps);
    }

    [Theory]
    [ClassData(typeof(InvalidRestoredSteps))]
    public void Restore_WhenStepsAreInvalid_ShouldThrowDomainException(AllocationStepDTO[] steps, string expectedException)
    {
        // Act & Assert
        var ex = Should.Throw<DomainException>(() => AllocationPipeline.Restore(steps));
        ex.Message.ShouldBe(expectedException);
    }

    [Fact]
    public void Allocate_WhenPercentStepIsFollowedByFixedStep_ShouldTakePercentFirstThenFixed()
    {
        // Arrange
        var pipeline = new AllocationPipeline(
        [
            new AllocationStepDTO(FundA, 0, AllocationStepType.Percent, 50),
            new AllocationStepDTO(FundB, 1, AllocationStepType.Fixed, 200),
            new AllocationStepDTO(FundC, 2, AllocationStepType.Remainder, null),
        ]);

        // Act
        var result = pipeline.Allocate(new Money(1000, "EUR"));

        // Assert
        result.ShouldBe([new FundAmount(FundA, 500), new FundAmount(FundB, 200), new FundAmount(FundC, 300)]);
    }

    [Fact]
    public void Allocate_WhenPercentStepsFollowEachOther_ShouldTakeEachFromTheSameBase()
    {
        // Arrange
        var pipeline = new AllocationPipeline(
        [
            new AllocationStepDTO(FundA, 0, AllocationStepType.Fixed, 1000),
            new AllocationStepDTO(FundB, 1, AllocationStepType.Percent, 50),
            new AllocationStepDTO(FundC, 2, AllocationStepType.Percent, 25),
            new AllocationStepDTO(FundA, 3, AllocationStepType.Fixed, 250),
            new AllocationStepDTO(FundB, 4, AllocationStepType.Remainder, null),
        ]);

        // Act
        var result = pipeline.Allocate(new Money(4000, "EUR"));

        // Assert
        result.Select(x => x.Amount).ShouldBe([1000m, 1500m, 750m, 250m, 500m]);
    }

    [Fact]
    public void Allocate_WhenFixedStepSeparatesPercentSteps_ShouldStartANewBase()
    {
        // Arrange
        var pipeline = new AllocationPipeline(
        [
            new AllocationStepDTO(FundA, 0, AllocationStepType.Percent, 10),
            new AllocationStepDTO(FundB, 1, AllocationStepType.Fixed, 100),
            new AllocationStepDTO(FundC, 2, AllocationStepType.Percent, 10),
            new AllocationStepDTO(FundA, 3, AllocationStepType.Remainder, null),
        ]);

        // Act
        var result = pipeline.Allocate(new Money(1000, "EUR"));

        // Assert
        result.Select(x => x.Amount).ShouldBe([100m, 100m, 80m, 720m]);
    }

    [Fact]
    public void Allocate_WhenStepsAreNotInOrder_ShouldRunThemBySequence()
    {
        // Arrange
        var pipeline = new AllocationPipeline(
        [
            new AllocationStepDTO(FundC, 2, AllocationStepType.Remainder, null),
            new AllocationStepDTO(FundB, 1, AllocationStepType.Fixed, 200),
            new AllocationStepDTO(FundA, 0, AllocationStepType.Percent, 50),
        ]);

        // Act
        var result = pipeline.Allocate(new Money(1000, "EUR"));

        // Assert
        result.ShouldBe([new FundAmount(FundA, 500), new FundAmount(FundB, 200), new FundAmount(FundC, 300)]);
    }

    [Fact]
    public void Allocate_WhenPercentsHaveFractionsOfACent_ShouldRoundEachShareTowardsZero()
    {
        // Arrange
        var pipeline = new AllocationPipeline(
        [
            new AllocationStepDTO(FundA, 0, AllocationStepType.Percent, 33.33m),
            new AllocationStepDTO(FundB, 1, AllocationStepType.Percent, 33.33m),
            new AllocationStepDTO(FundC, 2, AllocationStepType.Remainder, null),
        ]);

        // Act
        var result = pipeline.Allocate(new Money(10, "EUR"));

        // Assert
        result.ShouldBe([new FundAmount(FundA, 3.33m), new FundAmount(FundB, 3.33m), new FundAmount(FundC, 3.34m)]);
    }

    [Fact]
    public void Allocate_WhenNothingIsLeftForTheRemainder_ShouldLeaveItOut()
    {
        // Arrange
        var pipeline = new AllocationPipeline(
        [
            new AllocationStepDTO(FundA, 0, AllocationStepType.Fixed, 100),
            new AllocationStepDTO(FundB, 1, AllocationStepType.Remainder, null),
        ]);

        // Act
        var result = pipeline.Allocate(new Money(100, "EUR"));

        // Assert
        result.ShouldBe([new FundAmount(FundA, 100)]);
    }

    [Fact]
    public void Allocate_WhenPercentShareIsBelowOneCent_ShouldGiveEverythingToTheRemainder()
    {
        // Arrange
        var pipeline = new AllocationPipeline(
        [
            new AllocationStepDTO(FundA, 0, AllocationStepType.Percent, 50),
            new AllocationStepDTO(FundB, 1, AllocationStepType.Remainder, null),
        ]);

        // Act
        var result = pipeline.Allocate(new Money(0.01m, "EUR"));

        // Assert
        result.ShouldBe([new FundAmount(FundB, 0.01m)]);
    }

    [Fact]
    public void Allocate_WhenFundHasSeveralSteps_ShouldReturnAnAmountPerStep()
    {
        // Arrange
        var pipeline = new AllocationPipeline(
        [
            new AllocationStepDTO(FundA, 0, AllocationStepType.Fixed, 100),
            new AllocationStepDTO(FundB, 1, AllocationStepType.Percent, 50),
            new AllocationStepDTO(FundA, 2, AllocationStepType.Remainder, null),
        ]);

        // Act
        var result = pipeline.Allocate(new Money(300, "EUR"));

        // Assert
        result.ShouldBe([new FundAmount(FundA, 100), new FundAmount(FundB, 100), new FundAmount(FundA, 100)]);
    }

    [Fact]
    public void Allocate_WhenStepTakesMoneyBack_ShouldReturnEveryNonZeroStepAsItsFixedAmount()
    {
        // Arrange
        var pipeline = new AllocationPipeline(
        [
            new AllocationStepDTO(FundA, 0, AllocationStepType.Fixed, -30),
            new AllocationStepDTO(FundB, 1, AllocationStepType.Fixed, 0),
            new AllocationStepDTO(FundC, 2, AllocationStepType.Fixed, 30),
        ]);

        // Act
        var result = pipeline.Allocate(new Money(0, "EUR"));

        // Assert
        result.ShouldBe([new FundAmount(FundA, -30), new FundAmount(FundC, 30)]);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-100)]
    public void Allocate_WhenTotalIsBelowMinimum_ShouldThrowDomainException(decimal total)
    {
        // Arrange
        var pipeline = new AllocationPipeline(
        [
            new AllocationStepDTO(FundA, 0, AllocationStepType.Fixed, 100),
            new AllocationStepDTO(FundB, 1, AllocationStepType.Remainder, null),
        ]);

        // Act & Assert
        var ex = Should.Throw<DomainException>(() => pipeline.Allocate(new Money(total, "EUR")));
        ex.Message.ShouldBe($"Amount {total} EUR is below the allocation's minimum of 100 EUR.");
    }

    [Fact]
    public void Allocate_WhenTotalIsZero_And_StepsNeedNothing_ShouldReturnNothing()
    {
        // Arrange
        var pipeline = new AllocationPipeline([new AllocationStepDTO(FundA, 0, AllocationStepType.Remainder, null)]);

        // Act
        var result = pipeline.Allocate(new Money(0, "EUR"));

        // Assert
        result.ShouldBeEmpty();
    }

    public sealed class StepsWithMinimum : TheoryData<AllocationStepDTO[], decimal>
    {
        public StepsWithMinimum()
        {
            var remainder = new AllocationStepDTO(FundC, 9, AllocationStepType.Remainder, null);

            Add([remainder], 0);
            Add([new(FundA, 0, AllocationStepType.Percent, 50), remainder], 0);
            Add([new(FundA, 0, AllocationStepType.Fixed, 100), new(FundB, 1, AllocationStepType.Fixed, 50.5m), remainder], 150.5m);

            // 199.99 * 50% rounds down to 99.99, which leaves exactly 100.00
            Add([new(FundA, 0, AllocationStepType.Percent, 50), new(FundB, 1, AllocationStepType.Fixed, 100), remainder], 199.99m);
            Add([new(FundA, 0, AllocationStepType.Percent, 33.33m), new(FundB, 1, AllocationStepType.Fixed, 100), remainder], 149.98m);
            Add([new(FundA, 0, AllocationStepType.Fixed, 100), new(FundB, 1, AllocationStepType.Percent, 50), new(FundA, 2, AllocationStepType.Fixed, 100), remainder], 299.99m);
            Add([new(FundA, 0, AllocationStepType.Percent, 50), new(FundB, 1, AllocationStepType.Percent, 25), new(FundA, 2, AllocationStepType.Fixed, 100), remainder], 399.97m);
        }
    }

    [Theory]
    [ClassData(typeof(StepsWithMinimum))]
    public void Minimum_WhenStepsAreGiven_ShouldBeTheSmallestAmountThatFundsEveryFixedStep(AllocationStepDTO[] steps, decimal expected)
    {
        // Act
        var pipeline = new AllocationPipeline(steps);

        // Assert
        pipeline.Minimum.ShouldBe(expected);
    }

    [Theory]
    [InlineData(33.33, 100, 0)]
    [InlineData(33.33, 100, 0.01)]
    [InlineData(50, 100, 0)]
    [InlineData(50, 100, 0.05)]
    [InlineData(12.5, 77.77, 0)]
    [InlineData(12.5, 77.77, 0.1)]
    public void Allocate_WhenTotalIsAtOrAboveMinimum_ShouldFundTheFixedStep(decimal percent, decimal fixedAmount, decimal extra)
    {
        // Arrange
        var pipeline = new AllocationPipeline(
        [
            new AllocationStepDTO(FundA, 0, AllocationStepType.Percent, percent),
            new AllocationStepDTO(FundB, 1, AllocationStepType.Fixed, fixedAmount),
            new AllocationStepDTO(FundC, 2, AllocationStepType.Remainder, null),
        ]);

        // Act
        var result = pipeline.Allocate(new Money(pipeline.Minimum + extra, "EUR"));

        // Assert
        result.Single(x => x.FundId == FundB).Amount.ShouldBe(fixedAmount);
    }

    [Fact]
    public void Allocate_WhenTotalIsOneCentBelowMinimum_ShouldThrowDomainException()
    {
        // Arrange
        var pipeline = new AllocationPipeline(
        [
            new AllocationStepDTO(FundA, 0, AllocationStepType.Percent, 33.33m),
            new AllocationStepDTO(FundB, 1, AllocationStepType.Fixed, 100),
            new AllocationStepDTO(FundC, 2, AllocationStepType.Remainder, null),
        ]);

        // Act & Assert
        Should.Throw<DomainException>(() => pipeline.Allocate(new Money(pipeline.Minimum - 0.01m, "EUR")));
    }
}
