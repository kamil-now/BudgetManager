using BudgetManager.Application.Commands;
using BudgetManager.Application.Queries;
using BudgetManager.Domain.Models;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class GetBudgetsTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    [Fact]
    public async Task GetBudgets_WhenUserHasBudgets_ShouldReturnOnlyOwnBudgetsOrderedByName()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        await CreateBudgetAsync("Other User Budget");

        await MockAuthenticatedUserAsync();
        await CreateBudgetAsync("Travel");
        await CreateBudgetAsync("Household");

        // Act
        var result = await Mediator.Send(new GetBudgetsQuery());

        // Assert
        result.Select(x => x.Name).ShouldBe(["Household", "Travel"]);
    }

    [Fact]
    public async Task GetBudgets_WhenBudgetIsClosed_ShouldListItAfterTheOpenOnes()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var closed = await CreateBudgetAsync("Alpha");
        var successor = await Mediator.Send(new CloseBudgetCommand(closed, "Zulu", [new("Food")]));

        // Act
        var result = await Mediator.Send(new GetBudgetsQuery());

        // Assert
        result.Select(x => (x.Name, x.SuccessorId)).ShouldBe([("Zulu", (Guid?)null), ("Alpha", successor)]);
    }

    [Fact]
    public async Task GetBudgets_WhenBudgetsHaveTransactions_ShouldReturnEachBudgetsAccountTotalPerCurrency()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var household = await SeedBudgetAsync("Food");
        var travel = await SeedBudgetAsync("Flights");
        var food = FundId(household, "Food");
        var flights = FundId(travel, "Flights");
        await Mediator.Send(new CreateAccountCommand(household.Id, new(20, "USD"), "Dollars"));
        await SeedIncomeAsync(household.Accounts.Single().Id, amounts: new FundAmount(food, 100));
        await SeedExpenseAsync(await SeedAccountAsync(household.Id), food, 30);
        await SeedIncomeAsync(travel.Accounts.Single().Id, amounts: new FundAmount(flights, 50));
        await SeedExpenseAsync(travel.Accounts.Single().Id, flights, 50);

        // Act
        var result = await Mediator.Send(new GetBudgetsQuery());

        // Assert
        result.ShouldSatisfyAllConditions(
            x => x.Single(l => l.Id == household.Id).Balance.ShouldBe(new Balance([new Money(70, "EUR"), new Money(20, "USD")]), ignoreOrder: true),
            x => x.Single(l => l.Id == travel.Id).Balance.ShouldBeEmpty());
    }

    [Fact]
    public async Task GetBudgets_WhenUserHasNoBudgets_ShouldReturnEmpty()
    {
        // Arrange
        await MockAuthenticatedUserAsync();

        // Act
        var result = await Mediator.Send(new GetBudgetsQuery());

        // Assert
        result.ShouldBeEmpty();
    }

    private Task<Guid> CreateBudgetAsync(string name)
        => Mediator.Send(new CreateBudgetCommand(name, [new("Food")], [new(new(0, "EUR"), "Cash")]));
}
