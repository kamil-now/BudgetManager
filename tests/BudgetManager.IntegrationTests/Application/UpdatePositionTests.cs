using BudgetManager.Application.Commands;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class UpdatePositionTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    [Fact]
    public async Task UpdatePosition_WhenOpen_ShouldChangeIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (budget, id) = await SeedBudgetWithPositionAsync();
        var bank = await SeedAccountAsync(budget.Id);
        var rent = FundId(budget, "Rent");

        // Act
        await Mediator.Send(new UpdatePositionCommand(id, bank, rent, "Shares", PositionDate.AddDays(1), new(200, "USD"), 210, 19));

        // Assert
        var position = await GetPositionAsync(id);
        (position.AccountId, position.FundId, position.Name, position.OpenedOn, position.OpeningValue)
            .ShouldBe((bank, rent, "Shares", PositionDate.AddDays(1), new Money(200, "USD")));
        (position.LastValue, position.TaxPercent).ShouldBe((210, 19));
        position.LastValueDate.ShouldBe(new DateTimeOffset(DateTimeOffset.UtcNow.UtcDateTime.Date, TimeSpan.Zero));
    }

    [Theory]
    [InlineData(150, 50)]
    [InlineData(70, -30)]
    public async Task UpdatePosition_WhenClosed_ShouldChangeTheBookedTransactionInPlace(decimal value, decimal result)
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (budget, id) = await SeedBudgetWithPositionAsync();
        var cash = budget.Accounts.Single().Id;
        var rent = FundId(budget, "Rent");
        await ClosePositionAsync(id, 120);
        var booked = await DbContext.AccountTransactions.AsNoTracking().SingleAsync(x => x.AccountId == cash && !x.IsInitial);

        // Act
        await Mediator.Send(new UpdatePositionCommand(id, cash, rent, "Shares", PositionDate, new(100, "EUR"), value, ClosedOn: PositionDate.AddDays(10)));

        // Assert
        var transaction = await DbContext.AccountTransactions.AsNoTracking().SingleAsync(x => x.AccountId == cash && !x.IsInitial);
        (transaction.Id, transaction.CreatedAt, transaction.Value, transaction.Title, transaction.Date)
            .ShouldBe((booked.Id, booked.CreatedAt, new Money(result, "EUR"), "Shares", PositionDate.AddDays(10)));
        (await FundBalanceAsync(budget.Id, rent)).ShouldBe(result);
        (await FundBalanceAsync(budget.Id, FundId(budget, "Food"))).ShouldBe(0);
    }

    [Fact]
    public async Task UpdatePosition_WhenClosedWithoutResultAnyMore_ShouldRemoveTheBookedTransaction()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (budget, id) = await SeedBudgetWithPositionAsync();
        var cash = budget.Accounts.Single().Id;
        var food = FundId(budget, "Food");
        await ClosePositionAsync(id, 120);

        // Act
        await Mediator.Send(new UpdatePositionCommand(id, cash, food, "Bond", PositionDate, new(100, "EUR"), 100, ClosedOn: PositionDate));

        // Assert
        (await GetPositionAsync(id)).ResultId.ShouldBeNull();
        (await DbContext.AccountTransactions.CountAsync(x => x.AccountId == cash && !x.IsInitial)).ShouldBe(0);
        (await FundBalanceAsync(budget.Id, food)).ShouldBe(0);
    }

    [Fact]
    public async Task UpdatePosition_WhenTaxPercentHasThreeDecimals_ShouldThrowValidationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (budget, id) = await SeedBudgetWithPositionAsync();

        // Act & Assert
        var ex = await Should.ThrowAsync<ValidationException>(() => Mediator.Send(new UpdatePositionCommand(
            id, budget.Accounts.Single().Id, FundId(budget, "Food"), "Bond", PositionDate, new(100, "EUR"), TaxPercent: 19.001m)));
        ex.Message.ShouldBe("Tax percent value '19.001' cannot have more than 2 decimal places.");
    }

    [Fact]
    public async Task UpdatePosition_WhenAccountOfAnotherBudget_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (_, id) = await SeedBudgetWithPositionAsync();
        var other = await SeedBudgetAsync("Food");

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(new UpdatePositionCommand(
            id, other.Accounts.Single().Id, FundId(other, "Food"), "Bond", PositionDate, new(100, "EUR"))));
        ex.Message.ShouldBe("Investment target account must belong to the same budget as the current account.");
    }
}
