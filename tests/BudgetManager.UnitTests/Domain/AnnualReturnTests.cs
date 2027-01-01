using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Models;
using Shouldly;

namespace BudgetManager.UnitTests.Domain;

public class AnnualReturnTests
{
    private static readonly DateTimeOffset Opened = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(110, 100)]
    [InlineData(90, 730)]
    public void PercentOf_WhenOnePosition_ShouldCompoundItsGrowthToAYear(decimal value, int days)
    {
        // Arrange
        var expected = Math.Round((decimal)((Math.Pow((double)value / 100, 365d / days) - 1) * 100), 2);

        // Act
        var result = AnnualReturn.PercentOf([Closed(value, days)]);

        // Assert
        result.ShouldBe(expected);
    }

    [Theory]
    [InlineData(110, 8.1)]
    [InlineData(90, -10)]
    public void PercentOf_WhenTaxSet_ShouldLowerAGainAndNotALoss(decimal value, double expected)
    {
        // Act
        var result = AnnualReturn.PercentOf([Closed(value, 365, tax: 19)]);

        // Assert
        result.ShouldBe((decimal)expected);
    }

    [Fact]
    public void PercentOf_WhenPositionsOfDifferentDates_ShouldWeighThemByTheirTime()
    {
        // Act: both grow by 10% a year, the second one for two years, starting a year later
        var result = AnnualReturn.PercentOf([Closed(110, 365), Closed(121, 730, openedAfter: 365)]);

        // Assert
        result.ShouldBe(10);
    }

    [Fact]
    public void PercentOf_WhenTotalLoss_ShouldBeMinusHundred()
    {
        // Act
        var result = AnnualReturn.PercentOf([Closed(0, 365)]);

        // Assert
        result.ShouldBe(-100);
    }

    [Theory]
    [InlineData(1500, 41.6)]
    [InlineData(1050, -5.27)]
    public void PercentOf_WhenALaterPositionLosesEverything_ShouldTakeTheRateNearestZero(decimal firstValue, double expected)
    {
        // Act
        var result = AnnualReturn.PercentOf([Closed(firstValue, 365, openingValue: 1000), Closed(0, 182.5, openedAfter: 547.5)]);

        // Assert
        result.ShouldBe((decimal)expected);
    }

    [Fact]
    public void PercentOf_WhenNoRateFits_ShouldBeNull()
    {
        // Act
        var result = AnnualReturn.PercentOf([Closed(150, 365), Closed(0, 365, openedAfter: 730)]);

        // Assert
        result.ShouldBeNull();
    }

    [Fact]
    public void PercentOf_WhenNothingIsDatedAfterTheOpening_ShouldBeNull()
    {
        // Act
        var result = AnnualReturn.PercentOf([Closed(110, 0), NewPosition(0)]);

        // Assert
        result.ShouldBeNull();
    }

    [Fact]
    public void PercentOf_WhenAboveTenThousandPercent_ShouldBeNull()
    {
        // Act
        var result = AnnualReturn.PercentOf([Closed(110, 1)]);

        // Assert
        result.ShouldBeNull();
    }

    [Fact]
    public void PercentOf_WhenPayoutsWithoutAnUpdate_ShouldCountEachOnItsDate()
    {
        // Arrange
        var position = NewPosition(0, payouts: [new(Opened.AddDays(365), 5), new(Opened.AddDays(730), 5)]);

        // Act
        var result = AnnualReturn.PercentOf([position]);

        // Assert
        result.ShouldBe(5);
    }

    [Fact]
    public void PercentOf_WhenPayoutIsAfterTheLastUpdate_ShouldCountTheValueOnItsDate()
    {
        // Arrange
        var position = NewPosition(0, payouts: [new(Opened.AddDays(365), 5)]);
        position.Close(Opened.AddDays(100), 110);
        position.Reopen();

        // Act
        var result = AnnualReturn.PercentOf([position]);

        // Assert
        result.ShouldBe(15);
    }

    [Fact]
    public void PercentOf_WhenClosedOnTheOpeningDay_And_PayoutIsLater_ShouldCountThePosition()
    {
        // Arrange
        var position = NewPosition(0, payouts: [new(Opened.AddDays(365), 15)]);
        position.Close(Opened, 90);

        // Act
        var result = AnnualReturn.PercentOf([position]);

        // Assert
        result.ShouldBe(50);
    }

    [Fact]
    public void PercentOf_WhenTotalLoss_And_PayoutOnTheOpeningDay_ShouldBeMinusHundred()
    {
        // Arrange
        var position = NewPosition(0, payouts: [new(Opened, 5)]);
        position.Close(Opened.AddDays(365), 0);

        // Act
        var result = AnnualReturn.PercentOf([position]);

        // Assert
        result.ShouldBe(-100);
    }

    private static Position Closed(decimal value, double days, decimal? tax = null, double openedAfter = 0, decimal openingValue = 100)
    {
        var position = NewPosition(openedAfter, openingValue);
        if (tax is not null)
        {
            position.Update(position.Account, position.Fund, position.Name, position.OpenedOn, position.OpeningValue, null, tax, null);
        }
        position.Close(position.OpenedOn.AddDays(days), value);
        return position;
    }

    private static Position NewPosition(double openedAfter, decimal openingValue = 100, Payout[]? payouts = null)
    {
        var budget = Budget.Create(Guid.NewGuid(), "Budget", [("Cash", new Money(100, "EUR"))], ["Food"]);
        return Position.Create(budget.Accounts.Single(), budget.Funds.Single(), "Bond", Opened.AddDays(openedAfter), new Money(openingValue, "EUR"), payouts);
    }
}
