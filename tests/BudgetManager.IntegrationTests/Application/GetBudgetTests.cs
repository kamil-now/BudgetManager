using BudgetManager.Application.Commands;
using BudgetManager.Application.Models;
using BudgetManager.Application.Queries;
using BudgetManager.Application.Validators;
using BudgetManager.Domain.Models;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class GetBudgetTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private static CreateLedgerCommand ValidLedger() => new(
        "Ledger",
        [new("Main budget", [new CreateFundDTO("Food")])],
        [new(new(100, "EUR"), "Cash")],
        [new("Main budget", "Food", new(100, "EUR"))]);

    [Fact]
    public async Task GetBudget_WhenBudgetBelongsToUser_ShouldReturnBudgetWithFunds()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budgetId = await CreateBudgetAsync();

        // Act
        var result = await Mediator.Send(new GetBudgetQuery(budgetId));

        // Assert
        result.ShouldNotBeNull();
        result.Id.ShouldBe(budgetId);
        result.Name.ShouldBe("Main budget");
        result.Funds.ShouldHaveSingleItem().Name.ShouldBe("Food");
    }

    [Fact]
    public async Task GetBudget_WhenBudgetIsCreated_ShouldListFundsInTheOrderOfTheCommand()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledgerId = await Mediator.Send(new CreateLedgerCommand(
            "Ledger",
            [new("Main budget", [new CreateFundDTO("Rent"), new CreateFundDTO("Bills"), new CreateFundDTO("Food")])],
            [new(new(0, "EUR"), "Cash")]));
        var budgetId = (await Mediator.Send(new GetLedgerQuery(ledgerId))).Budgets.Single().Id;

        // Act
        var result = await Mediator.Send(new GetBudgetQuery(budgetId));

        // Assert
        result.Funds.Select(x => x.Name).ShouldBe(["Rent", "Bills", "Food"]);
    }

    [Fact]
    public async Task GetBudget_WhenBudgetBelongsToAnotherUser_ShouldThrowAuthorizationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budgetId = await CreateBudgetAsync();

        await MockAuthenticatedUserAsync();

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() => Mediator.Send(new GetBudgetQuery(budgetId)));
    }

    [Fact]
    public async Task GetBudget_WhenFundsHaveTransactions_ShouldReturnFundAndBudgetBalances()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledgerId = await Mediator.Send(new CreateLedgerCommand(
            "Ledger",
            [new("Main budget",
            [
                new CreateFundDTO("Food"),
                new CreateFundDTO("Rent"),
            ])],
            [new(new(0, "EUR"), "Cash")]));
        var ledger = await Mediator.Send(new GetLedgerQuery(ledgerId));
        var budgetId = ledger.Budgets.Single().Id;
        var food = FundId(ledger, "Food");
        var rent = FundId(ledger, "Rent");
        foreach (var value in new[] { new Money(100, "EUR"), new Money(50, "EUR"), new Money(30, "USD") })
        {
            await SeedAllocationAsync(ledgerId, value.Currency, DateTimeOffset.UtcNow, new FundAmount(food, value.Amount));
        }

        // Act
        var result = await Mediator.Send(new GetBudgetQuery(budgetId));

        // Assert
        var expected = new Balance([new Money(150, "EUR"), new Money(30, "USD")]);
        result.ShouldSatisfyAllConditions(
            x => x.Funds.Single(f => f.Id == food).Balance.ShouldBe(expected, ignoreOrder: true),
            x => x.Funds.Single(f => f.Id == rent).Balance.ShouldBeEmpty(),
            x => x.Balance.ShouldBe(expected, ignoreOrder: true));
    }

    [Fact]
    public async Task GetBudget_WhenAnExpenseUsesAFund_ShouldReturnOnlyThatFundAsUsed()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent");
        await SeedExpenseAsync(ledger.Accounts.Single().Id, FundId(ledger, "Food"), 20);

        // Act
        var result = await Mediator.Send(new GetBudgetQuery(ledger.Budgets.Single().Id));

        // Assert
        result.Funds.Where(x => x.IsUsed).ShouldHaveSingleItem().Name.ShouldBe("Food");
    }

    private async Task<Guid> CreateBudgetAsync()
    {
        var ledgerId = await Mediator.Send(ValidLedger());
        var ledger = await Mediator.Send(new GetLedgerQuery(ledgerId));
        return ledger.Budgets.First().Id;
    }
}
