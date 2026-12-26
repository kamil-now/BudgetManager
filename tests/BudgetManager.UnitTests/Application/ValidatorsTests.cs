using BudgetManager.Application.Models;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Enums;
using BudgetManager.Domain.Models;
using Shouldly;

namespace BudgetManager.UnitTests.Application;

public class ValidatorsTests
{
    [Fact]
    public void EnsureNotEmpty_WhenIdIsEmptyGuid_ShouldThrowValidationException()
    {
        // Arrange
        var ledgerId = Guid.Empty;

        // Act & Assert
        var ex = Should.Throw<ValidationException>(() => ledgerId.EnsureNotEmpty());
        ex.Message.ShouldBeEquivalentTo("ledgerId cannot be empty.");
    }

    [Fact]
    public void EnsureNotEmpty_WhenIdIsSet_ShouldReturnIt()
    {
        // Arrange
        var ledgerId = Guid.NewGuid();

        // Act
        var result = ledgerId.EnsureNotEmpty();

        // Assert
        result.ShouldBe(ledgerId);
    }

    [Fact]
    public void EnsureNotLongerThan_WhenCountExceedsMax_ShouldThrowValidationException()
    {
        // Arrange
        var max = 1;
        var input = (string[])["1", "2"];

        // Act & Assert
        var ex = Should.Throw<ValidationException>(() => input.EnsureNotLongerThan(max));
        ex.Message.ShouldBeEquivalentTo($"input value is too long. Max length is {max}.");
    }

    [Fact]
    public void EnsureNotLongerThan_WhenCountDoesNotExceedMax_ShouldReturnInput()
    {
        // Arrange
        var max = 2;
        var input = (string[])["1", "2"];

        // Act 
        var result = input.EnsureNotLongerThan(max);

        // Assert
        result.ShouldBeEquivalentTo(input);
    }

    [Fact]
    public void EnsureNonnegative_WhenValueIsNegative_ShouldThrowValidationException()
    {
        // Arrange
        var input = -1;

        // Act & Assert
        var ex = Should.Throw<ValidationException>(() => input.EnsureNonnegative("ParamName"));
        ex.Message.ShouldBeEquivalentTo("ParamName must be greater than or equal zero.");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void EnsureNonnegative_WhenValueIsNonNegative_ShouldReturnInput(int input)
    {
        // Act 
        var result = input.EnsureNonnegative();

        // Assert
        result.ShouldBeEquivalentTo(input);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void EnsurePositive_WhenValueIsNotPositive_ShouldThrowValidationException(decimal input)
    {
        // Act & Assert
        var ex = Should.Throw<ValidationException>(() => input.EnsurePositive("ParamName"));
        ex.Message.ShouldBeEquivalentTo("ParamName must be greater than zero.");
    }

    [Fact]
    public void EnsureNotEmpty_WhenCollectionIsEmpty_ShouldThrowValidationException()
    {
        // Arrange
        var input = Array.Empty<int>();

        // Act & Assert
        var ex = Should.Throw<ValidationException>(() => input.EnsureNotEmpty());
        ex.Message.ShouldBeEquivalentTo("input cannot be empty.");
    }

    [Fact]
    public void EnsureNotEmpty_WhenCollectionIsNotEmpty_ShouldReturnInput()
    {
        // Arrange
        var input = (string[])["1"];

        // Act 
        var result = input.EnsureNotEmpty();

        // Assert
        result.ShouldBeEquivalentTo(input);
    }

    [Theory]
    [InlineData(0.000000000000000001, "US", "input currency value 'US' is not a valid currency code.")]
    [InlineData(1, "usds", "input currency value 'usds' is not a valid currency code.")]
    [InlineData(1, "usd", "input currency value 'usd' is not a valid currency code.")]
    [InlineData(1, "Eur", "input currency value 'Eur' is not a valid currency code.")]
    [InlineData(-1, "?", "input currency value '?' is not a valid currency code.")]
    [InlineData(1.234, "USD", "input amount value '1.234' cannot have more than 2 decimal places.")]
    public void EnsureValidMoney_WhenMoneyIsInvalid_ShouldThrowValidationException(decimal amount, string currency, string expectedException)
    {
        // Arrange
        var input = new Money(amount, currency);

        // Act & Assert
        var ex = Should.Throw<ValidationException>(() => input.EnsureValidMoney());
        ex.Message.ShouldBeEquivalentTo(expectedException);
    }

    [Theory]
    [InlineData(0, "USD")]
    [InlineData(123456789.12, "USD")]
    [InlineData(0.01, "USD")]
    [InlineData(1, "EUR")]
    [InlineData(1, "XCD")]
    public void EnsureValidMoney_WhenMoneyIsValid_ShouldReturnInput(decimal amount, string currency)
    {
        // Arrange
        var input = new Money(amount, currency);

        // Act 
        var result = input.EnsureValidMoney();

        // Assert
        result.ShouldBeEquivalentTo(input);
    }

    [Fact]
    public void EnsureValidAmount_WhenValueIsTooLarge_ShouldThrowValidationException()
    {
        // Arrange
        var input = -Constants.MaxMoneyAmount - 1;

        // Act & Assert
        var ex = Should.Throw<ValidationException>(() => input.EnsureValidAmount());
        ex.Message.ShouldBeEquivalentTo($"input value '{input}' is too large. Max absolute value is {Constants.MaxMoneyAmount}.");
    }

    [Fact]
    public void EnsureValidCurrency_WhenValueIsNull_ShouldThrowValidationException()
    {
        // Arrange
        string input = null!;

        // Act & Assert
        var ex = Should.Throw<ValidationException>(() => input.EnsureValidCurrency());
        ex.Message.ShouldBeEquivalentTo("input value '' is not a valid currency code.");
    }

    [Fact]
    public void EnsureNotMorePreciseThan_WhenValueHasTooManyDecimalPlaces_ShouldThrowValidationException()
    {
        // Arrange
        var input = 1.001m;

        // Act & Assert
        var ex = Should.Throw<ValidationException>(() => input.EnsureNotMorePreciseThan(2));
        ex.Message.ShouldBeEquivalentTo($"input value '{input}' cannot have more than 2 decimal places.");
    }

    public sealed class InvalidFunds : TheoryData<CreateFundDTO[], string>
    {
        public InvalidFunds()
        {
            Add([new(string.Empty)], "Fund name cannot be empty.");
            Add([new(new string('a', Constants.MaxNameLength + 1))], $"Fund name value is too long. Max length is {Constants.MaxNameLength}.");
            Add([null!], "Fund cannot be empty.");
        }
    }

    [Theory]
    [ClassData(typeof(InvalidFunds))]
    public void EnsureValidFunds_WhenFundsAreInvalid_ShouldThrowValidationException(CreateFundDTO[] funds, string expectedException)
    {
        // Act & Assert
        var ex = Should.Throw<ValidationException>(() => funds.EnsureValidFunds());
        ex.Message.ShouldBeEquivalentTo(expectedException);
    }

    public sealed class ValidFunds : TheoryData<CreateFundDTO[]>
    {
        public ValidFunds()
        {
            Add([new("Fund")]);
            Add([new("Fund A"), new("Fund B")]);
        }
    }

    [Theory]
    [ClassData(typeof(ValidFunds))]
    public void EnsureValidFunds_WhenFundsAreValid_ShouldReturnInput(CreateFundDTO[] funds)
    {
        // Act
        var result = funds.EnsureValidFunds();

        // Assert
        result.ShouldBeSameAs(funds);
    }

    public sealed class InvalidInitialFundAmounts : TheoryData<InitialFundAmountDTO[], string>
    {
        public InvalidInitialFundAmounts()
        {
            const string name = "Initial allocation to Household / Food";

            Add([null!], "Initial allocation cannot be empty.");
            Add([new("Household", "Food", null!)], $"{name} value cannot be empty.");
            Add([new("Household", "Food", new(1.234m, "EUR"))], $"{name} amount value '{1.234m}' cannot have more than {Constants.MoneyDecimalPlaces} decimal places.");
            Add([new("Household", "Food", new(100, "EU"))], $"{name} currency value 'EU' is not a valid currency code.");
        }
    }

    [Theory]
    [ClassData(typeof(InvalidInitialFundAmounts))]
    public void EnsureValidInitialFundAmounts_WhenAmountsAreInvalid_ShouldThrowValidationException(InitialFundAmountDTO[] amounts, string expectedException)
    {
        // Act & Assert
        var ex = Should.Throw<ValidationException>(() => amounts.EnsureValidInitialFundAmounts());
        ex.Message.ShouldBe(expectedException);
    }

    [Fact]
    public void EnsureValidInitialFundAmounts_WhenAmountsAreValid_ShouldReturnThem()
    {
        // Arrange
        InitialFundAmountDTO[] amounts = [new("Household", "Food", new(100, "EUR"))];

        // Act
        var result = amounts.EnsureValidInitialFundAmounts();

        // Assert
        result.ShouldBe(amounts);
    }

    [Fact]
    public void EnsureValidInitialFundAmounts_WhenAmountsAreMissing_ShouldReturnNone()
    {
        // Arrange
        InitialFundAmountDTO[]? amounts = null;

        // Act
        var result = amounts.EnsureValidInitialFundAmounts();

        // Assert
        result.ShouldBeEmpty();
    }

    public sealed class InvalidAllocationSteps : TheoryData<AllocationStepDTO[], string>
    {
        public InvalidAllocationSteps()
        {
            var fixedStep = new AllocationStepDTO(Guid.NewGuid(), 0, AllocationStepType.Fixed, 100);
            const string name = "Allocation step";

            Add([null!], $"{name} cannot be empty.");
            Add([fixedStep with { FundId = Guid.Empty }], $"{name} fund cannot be empty.");
            Add([fixedStep with { Sequence = -1 }], $"{name} sequence must be greater than or equal zero.");
            Add([fixedStep with { Value = 1.234m }], $"{name} amount value '{1.234m}' cannot have more than 2 decimal places.");
            Add([fixedStep with { Type = AllocationStepType.Percent, Value = 1.234m }], $"{name} percent value '{1.234m}' cannot have more than 2 decimal places.");
            Add([fixedStep with { Type = (AllocationStepType)3 }], $"{name} type '3' is not valid.");
        }
    }

    [Theory]
    [ClassData(typeof(InvalidAllocationSteps))]
    public void EnsureValidAllocationSteps_WhenStepsAreInvalid_ShouldThrowValidationException(AllocationStepDTO[] steps, string expectedException)
    {
        // Act & Assert
        var ex = Should.Throw<ValidationException>(() => steps.EnsureValidAllocationSteps());
        ex.Message.ShouldBe(expectedException);
    }

    [Fact]
    public void EnsureValidAllocationSteps_WhenStepsAreValid_ShouldReturnThem()
    {
        // Arrange
        AllocationStepDTO[] steps =
        [
            new(Guid.NewGuid(), 0, AllocationStepType.Fixed, 100),
            new(Guid.NewGuid(), 1, AllocationStepType.Percent, 12.5m),
            new(Guid.NewGuid(), 2, AllocationStepType.Remainder),
        ];

        // Act
        var result = steps.EnsureValidAllocationSteps();

        // Assert
        result.ShouldBe(steps);
    }

    [Fact]
    public void EnsureValidRange_WhenFromIsLaterThanTo_ShouldThrowValidationException()
    {
        // Arrange
        DateTimeOffset? from = DateTimeOffset.UtcNow;
        DateTimeOffset? to = from.Value.AddDays(-1);

        // Act & Assert
        var ex = Should.Throw<ValidationException>(() => from.EnsureValidRange(to));
        ex.Message.ShouldBeEquivalentTo("From cannot be later than To.");
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void EnsureValidRange_WhenFromIsNotLaterThanToOrEitherIsMissing_ShouldNotThrow(bool hasFrom, bool hasTo)
    {
        // Arrange
        var now = DateTimeOffset.UtcNow;
        DateTimeOffset? from = hasFrom ? now : null;
        DateTimeOffset? to = hasTo ? now : null;

        // Act & Assert
        Should.NotThrow(() => from.EnsureValidRange(to));
    }
}
