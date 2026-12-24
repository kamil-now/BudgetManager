using BudgetManager.Application.Commands;
using BudgetManager.Application.Queries;
using BudgetManager.Domain.Models;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class GetLedgersTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    [Fact]
    public async Task GetLedgers_WhenUserHasLedgers_ShouldReturnOnlyOwnLedgersOrderedByName()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        await CreateLedgerAsync("Other User Ledger");

        await MockAuthenticatedUserAsync();
        await CreateLedgerAsync("Travel");
        await CreateLedgerAsync("Household");

        // Act
        var result = await Mediator.Send(new GetLedgersQuery());

        // Assert
        result.Select(x => x.Name).ShouldBe(["Household", "Travel"]);
    }

    [Fact]
    public async Task GetLedgers_WhenLedgersHaveTransactions_ShouldReturnEachLedgersAccountTotalPerCurrency()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var household = await SeedLedgerAsync("Food");
        var travel = await SeedLedgerAsync("Flights");
        var food = FundId(household, "Food");
        var flights = FundId(travel, "Flights");
        await Mediator.Send(new CreateAccountCommand(household.Id, new(20, "USD"), "Dollars"));
        await SeedIncomeAsync(household.Accounts.Single().Id, amounts: new FundAmount(food, 100));
        await SeedExpenseAsync(await SeedAccountAsync(household.Id), food, 30);
        await SeedIncomeAsync(travel.Accounts.Single().Id, amounts: new FundAmount(flights, 50));
        await SeedExpenseAsync(travel.Accounts.Single().Id, flights, 50);

        // Act
        var result = await Mediator.Send(new GetLedgersQuery());

        // Assert
        result.ShouldSatisfyAllConditions(
            x => x.Single(l => l.Id == household.Id).Balance.ShouldBe(new Balance([new Money(70, "EUR"), new Money(20, "USD")]), ignoreOrder: true),
            x => x.Single(l => l.Id == travel.Id).Balance.ShouldBeEmpty());
    }

    [Fact]
    public async Task GetLedgers_WhenUserHasNoLedgers_ShouldReturnEmpty()
    {
        // Arrange
        await MockAuthenticatedUserAsync();

        // Act
        var result = await Mediator.Send(new GetLedgersQuery());

        // Assert
        result.ShouldBeEmpty();
    }

    private Task<Guid> CreateLedgerAsync(string name)
        => Mediator.Send(new CreateLedgerCommand(name, [new("Budget", [new("Food")])], [new(new(0, "EUR"), "Cash")]));
}
