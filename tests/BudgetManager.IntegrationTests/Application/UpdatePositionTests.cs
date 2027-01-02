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
        await SeedInitialBalanceAsync(bank, new(200, "USD"));
        await SeedAllocationAsync(budget.Id, "USD", PositionDate, new FundAmount(rent, 200));

        // Act
        await Mediator.Send(new UpdatePositionCommand(id, bank, rent, "Shares", PositionDate.AddDays(1), new(200, "USD"), 210, 19, PositionDate.AddDays(5)));

        // Assert
        var position = await GetPositionAsync(id);
        (position.AccountId, position.FundId, position.Name, position.OpenedOn, position.OpeningValue)
            .ShouldBe((bank, rent, "Shares", PositionDate.AddDays(1), new Money(200, "USD")));
        (position.LastValue, position.TaxPercent).ShouldBe((210, 19));
        position.LastValueDate.ShouldBe(PositionDate.AddDays(5));
    }

    [Fact]
    public async Task UpdatePosition_WhenOpeningDateIsAfterTheLastUpdate_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (budget, id) = await SeedBudgetWithPositionAsync();
        var command = new UpdatePositionCommand(
            id, budget.Accounts.Single().Id, FundId(budget, "Food"), "Bond", PositionDate, new(100, "EUR"), 110, LastValueDate: PositionDate);
        await Mediator.Send(command);

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(command with { OpenedOn = PositionDate.AddDays(1) }));
        ex.Message.ShouldBe("Opening date cannot be after the last update.");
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
        await Mediator.Send(new UpdatePositionCommand(id, cash, rent, "Shares", PositionDate, new(100, "EUR"), value, LastValueDate: PositionDate.AddDays(10)));

        // Assert
        var transaction = await DbContext.AccountTransactions.AsNoTracking().SingleAsync(x => x.AccountId == cash && !x.IsInitial);
        (transaction.Id, transaction.CreatedAt, transaction.Value, transaction.Title, transaction.Date)
            .ShouldBe((booked.Id, booked.CreatedAt, new Money(result, "EUR"), "Shares", PositionDate.AddDays(10)));
        (await FundBalanceAsync(budget.Id, rent)).ShouldBe(result);
        (await FundBalanceAsync(budget.Id, FundId(budget, "Food"))).ShouldBe(200);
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
        await Mediator.Send(new UpdatePositionCommand(id, cash, food, "Bond", PositionDate, new(100, "EUR"), 100, LastValueDate: PositionDate));

        // Assert
        (await GetPositionAsync(id)).ResultId.ShouldBeNull();
        (await DbContext.AccountTransactions.CountAsync(x => x.AccountId == cash && !x.IsInitial)).ShouldBe(0);
        (await FundBalanceAsync(budget.Id, food)).ShouldBe(200);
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

    [Fact]
    public async Task UpdatePosition_WhenEarlierPayoutsAreSent_ShouldReplaceThem()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (budget, id) = await SeedBudgetWithPositionAsync();
        var command = new UpdatePositionCommand(
            id, budget.Accounts.Single().Id, FundId(budget, "Food"), "Bond", PositionDate, new(100, "EUR"), EarlierPayouts: [new(PositionDate, 1)]);
        await Mediator.Send(command);

        // Act
        await Mediator.Send(command with { EarlierPayouts = [new(PositionDate, 2)] });

        // Assert
        (await GetPositionAsync(id)).EarlierPayouts.ShouldBe([new(PositionDate, 2)]);
    }

    [Fact]
    public async Task UpdatePosition_WhenItHasALinkedIncome_ShouldLeaveTheIncomeUnchanged()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (budget, id) = await SeedBudgetWithPositionAsync();
        var cash = budget.Accounts.Single().Id;
        var bank = await SeedAccountAsync(budget.Id, 100);
        await SeedAllocationAsync(budget.Id, "EUR", PositionDate, new FundAmount(FundId(budget, "Rent"), 100));
        var incomeId = await SeedPayoutAsync(cash, id);

        // Act
        await Mediator.Send(new UpdatePositionCommand(id, bank, FundId(budget, "Rent"), "Shares", PositionDate, new(100, "EUR")));

        // Assert
        var income = await GetTransactionAsync(incomeId);
        (income.AccountId, income.Title, income.PositionId).ShouldBe((cash, "Income", id));
    }

    [Theory]
    [InlineData(true, "USD", 0, "The currency of an investment with payouts cannot be changed.")]
    [InlineData(false, "USD", 0, "The currency of an investment with payouts cannot be changed.")]
    [InlineData(true, "EUR", 31, "Opening date cannot be after the first payout.")]
    [InlineData(false, "EUR", 31, "Payout date cannot be before the opening date.")]
    public async Task UpdatePosition_WhenChangeDoesNotFitThePayouts_ShouldThrowDomainException(bool isLinked, string currency, int days, string message)
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (budget, id) = await SeedBudgetWithPositionAsync();
        var command = new UpdatePositionCommand(id, budget.Accounts.Single().Id, FundId(budget, "Food"), "Bond", PositionDate, new(100, "EUR"));
        if (isLinked)
        {
            await SeedPayoutAsync(command.AccountId, id);
        }
        else
        {
            command = command with { EarlierPayouts = [new(PositionDate.AddDays(30), 5)] };
            await Mediator.Send(command);
        }

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(
            command with { OpenedOn = PositionDate.AddDays(days), OpeningValue = new(100, currency) }));
        ex.Message.ShouldBe(message);
    }
}
