using BudgetManager.Domain;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Enums;
using BudgetManager.Domain.Models;
using Shouldly;

namespace BudgetManager.UnitTests.Domain;

public class AllocationTests
{
    private static readonly Guid LedgerId = Guid.NewGuid();
    private static readonly Guid Food = Guid.NewGuid();
    private static readonly Guid Rent = Guid.NewGuid();
    private static readonly DateTimeOffset Date = new(2026, 3, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_WhenAmountsAreGiven_ShouldCreateRowsStampedWithDate()
    {
        // Act
        var allocation = Allocation.Create(LedgerId, new Money(100, "EUR"), Date, [new AllocationRule(Food, 0, AllocationType.Fixed, 30), new AllocationRule(Rent, 1, AllocationType.Fixed, 70)]);

        // Assert
        allocation.ShouldSatisfyAllConditions(
            x => x.LedgerId.ShouldBe(LedgerId),
            x => x.Currency.ShouldBe("EUR"),
            x => x.IsInitial.ShouldBeFalse(),
            x => x.Total.ShouldBe(100),
            x => x.Transactions.Select(t => (t.FundId, t.Value, t.Date, t.AllocationId)).ShouldBe([
                (Food, new Money(30, "EUR"), Date, allocation.Id),
                (Rent, new Money(70, "EUR"), Date, allocation.Id)]));
    }

    [Fact]
    public void CreateInitial_WhenCalled_ShouldCreateInitialAllocationWithDefaultDate()
    {
        // Act
        var allocation = Allocation.CreateInitial(LedgerId, "EUR", [new FundAmount(Food, 30)]);

        // Assert
        allocation.ShouldSatisfyAllConditions(
            x => x.IsInitial.ShouldBeTrue(),
            x => x.Date.ShouldBe(default),
            x => x.Transactions.ShouldHaveSingleItem().Date.ShouldBe(default));
    }

    [Fact]
    public void Update_WhenAllocationIsInitial_And_DateChanges_ShouldThrowInvalidOperationException()
    {
        // Arrange
        var allocation = Allocation.CreateInitial(LedgerId, "EUR", [new FundAmount(Food, 30)]);

        // Act & Assert
        Should.Throw<InvalidOperationException>(() => allocation.Update("EUR", Date, null));
    }

    [Fact]
    public void Update_WhenAllocationIsInitial_And_DateStays_ShouldStayInitial()
    {
        // Arrange
        var allocation = Allocation.CreateInitial(LedgerId, "EUR", [new FundAmount(Food, 30)]);

        // Act
        allocation.Update("PLN", default, null);

        // Assert
        allocation.ShouldSatisfyAllConditions(
            x => x.IsInitial.ShouldBeTrue(),
            x => x.Currency.ShouldBe("PLN"));
    }

    [Fact]
    public void Update_WhenCalled_ShouldRestampRows()
    {
        // Arrange
        var allocation = Allocation.Create(LedgerId, new Money(100, "EUR"), Date, [new AllocationRule(Food, 0, AllocationType.Fixed, 30), new AllocationRule(Rent, 1, AllocationType.Fixed, 70)]);
        var newDate = Date.AddDays(5);

        // Act
        allocation.Update("PLN", newDate, "Bonus");

        // Assert
        allocation.ShouldSatisfyAllConditions(
            x => x.Currency.ShouldBe("PLN"),
            x => x.Date.ShouldBe(newDate),
            x => x.Title.ShouldBe("Bonus"),
            x => x.Transactions.ShouldAllBe(t => t.Date == newDate));
    }

    [Fact]
    public void Create_WhenTitleIsGiven_ShouldKeepIt()
    {
        // Act
        var allocation = Allocation.Create(LedgerId, new Money(30, "EUR"), Date, [new AllocationRule(Food, 0, AllocationType.Fixed, 30)], "initial ");

        // Assert
        allocation.Title.ShouldBe("initial ");
    }

    [Fact]
    public void Create_WhenMoneyMovesBetweenFunds_ShouldCreateNegativeAndPositiveRowsTotallingZero()
    {
        // Act
        var allocation = Allocation.Create(
            LedgerId,
            new Money(0, "EUR"),
            Date,
            [new AllocationRule(Food, 0, AllocationType.Fixed, -30), new AllocationRule(Rent, 1, AllocationType.Fixed, 30)]);

        // Assert
        allocation.ShouldSatisfyAllConditions(
            x => x.Total.ShouldBe(0),
            x => x.Transactions.Select(t => t.Value.Amount).ShouldBe([-30m, 30m]));
    }

    [Fact]
    public void CreateForIncome_WhenIncomeIsPositive_ShouldTakeItsIdDateAndCurrency()
    {
        // Arrange
        var income = AccountTransaction.Create(Guid.NewGuid(), new Money(100, "PLN"), Date, "Salary");

        // Act
        var allocation = Allocation.CreateForIncome(LedgerId, income, [new AllocationRule(Food, 0, AllocationType.Fixed, 40)]);

        // Assert
        allocation.ShouldSatisfyAllConditions(
            x => x.IncomeId.ShouldBe(income.Id),
            x => x.LedgerId.ShouldBe(LedgerId),
            x => x.Date.ShouldBe(Date),
            x => x.Currency.ShouldBe("PLN"),
            x => x.Title.ShouldBeNull(),
            x => x.IsInitial.ShouldBeFalse());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-10)]
    public void CreateForIncome_WhenTransactionIsNotIncome_ShouldThrowInvalidOperationException(decimal amount)
    {
        // Arrange
        var transaction = AccountTransaction.Create(Guid.NewGuid(), new Money(amount, "EUR"), Date, "Lunch");

        // Act & Assert
        Should.Throw<InvalidOperationException>(() =>
            Allocation.CreateForIncome(LedgerId, transaction, [new AllocationRule(Food, 0, AllocationType.Fixed, 5)]));
    }

    [Fact]
    public void Create_WhenStepsAreGiven_ShouldStoreThemInSequenceOrder()
    {
        // Act
        var allocation = Allocation.Create(
            LedgerId,
            new Money(100, "EUR"),
            Date,
            [
                new AllocationRule(Food, 2, AllocationType.Remainder, 0),
                new AllocationRule(Food, 0, AllocationType.Fixed, 30),
                new AllocationRule(Rent, 1, AllocationType.Percent, 50)
            ]);

        // Assert
        allocation.ShouldSatisfyAllConditions(
            x => x.Steps.OrderBy(s => s.Sequence).Select(s => s.Sequence).ShouldBe([0, 1, 2]),
            x => x.Steps.OrderBy(s => s.Sequence).Select(s => s.Value).ShouldBe([30m, 50m, null]),
            x => x.Steps.ShouldAllBe(s => s.AllocationId == x.Id));
    }

    [Fact]
    public void CreateInitial_WhenCalled_ShouldStoreFixedSteps()
    {
        // Act
        var allocation = Allocation.CreateInitial(LedgerId, "EUR", [new FundAmount(Food, 30), new FundAmount(Rent, 70)]);

        // Assert
        allocation.Steps.Select(x => (x.FundId, x.Sequence, x.Type, x.Value)).ShouldBe([
            (Food, 0, AllocationType.Fixed, (decimal?)30),
            (Rent, 1, AllocationType.Fixed, (decimal?)70)]);
    }

    [Fact]
    public void Split_WhenCalled_ShouldReplaceStepsAndRows()
    {
        // Arrange
        var allocation = Allocation.Create(LedgerId, new Money(100, "EUR"), Date, [new AllocationRule(Food, 0, AllocationType.Fixed, 100)]);

        // Act
        allocation.Split([new AllocationRule(Rent, 0, AllocationType.Percent, 50), new AllocationRule(Food, 1, AllocationType.Remainder, 0)], 80);

        // Assert
        allocation.ShouldSatisfyAllConditions(
            x => x.Steps.Select(s => s.FundId).ShouldBe([Rent, Food]),
            x => x.Transactions.Select(t => (t.FundId, t.Value.Amount)).ShouldBe([(Rent, 40m), (Food, 40m)]));
    }
}
