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
    [Fact]
    public async Task GetBudget_WhenBudgetBelongsToAnotherUser_ShouldThrowAuthorizationException()
    {
        // Arrange
        var budgetId = await CreateBudgetOfAnotherUserAsync();

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() => Mediator.Send(new GetBudgetQuery(budgetId)));
    }

    [Fact]
    public async Task GetBudget_WhenBudgetIsCreated_ShouldListAccountsAndFundsInTheOrderOfTheCommand()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budgetId = await Mediator.Send(new CreateBudgetCommand(
            $"Budget {Guid.NewGuid()}",
            [new CreateFundDTO("Rent"), new CreateFundDTO("Bills")],
            [new CreateAccountDTO(new(0, "EUR"), "Savings"), new CreateAccountDTO(new(0, "EUR"), "Cash")]));

        // Act
        var result = await Mediator.Send(new GetBudgetQuery(budgetId));

        // Assert
        result.Accounts.Select(x => x.Name).ShouldBe(["Savings", "Cash"]);
        result.Funds.Select(x => x.Name).ShouldBe(["Rent", "Bills"]);
    }

    [Fact]
    public async Task GetBudgetStatistics_WhenBudgetBelongsToAnotherUser_ShouldThrowAuthorizationException()
    {
        // Arrange
        var budgetId = await CreateBudgetOfAnotherUserAsync();

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() => Mediator.Send(new GetBudgetStatisticsQuery(budgetId, new())));
    }

    [Fact]
    public async Task GetBudget_WhenAccountAndFundAreArchived_ShouldReturnThemMarkedWithTheirBalances()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");
        var account = budget.Accounts.Single();
        await SeedIncomeAsync(account.Id, amounts: new FundAmount(FundId(budget, "Food"), 40));
        await SeedExpenseAsync(account.Id, FundId(budget, "Food"), 15);
        await Mediator.Send(new UpdateAccountCommand(account.Id, account.Name, IsArchived: true));
        await ArchiveFundAsync(budget, "Food");

        // Act
        var result = await Mediator.Send(new GetBudgetQuery(budget.Id));

        // Assert
        result.Accounts.ShouldHaveSingleItem().ShouldSatisfyAllConditions(
            x => x.IsArchived.ShouldBeTrue(),
            x => x.Balance["EUR"].ShouldBe(25));
        result.Funds.ShouldHaveSingleItem().ShouldSatisfyAllConditions(
            x => x.IsArchived.ShouldBeTrue(),
            x => x.Balance["EUR"].ShouldBe(25));
    }

    [Fact]
    public async Task GetBudget_WhenAnExpenseUsesAFund_ShouldReturnOnlyThatFundAsUsed()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food", "Rent");
        await SeedExpenseAsync(budget.Accounts.Single().Id, FundId(budget, "Food"), 20);

        // Act
        var result = await Mediator.Send(new GetBudgetQuery(budget.Id));

        // Assert
        result.Funds.Where(x => x.IsUsed).ShouldHaveSingleItem().Name.ShouldBe("Food");
    }

    [Fact]
    public async Task GetBudget_WhenFundsHaveAllocationsInSeveralCurrencies_ShouldReturnTheirBalances()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food", "Rent");
        var food = FundId(budget, "Food");
        foreach (var value in new[] { new Money(100, "EUR"), new Money(50, "EUR"), new Money(30, "USD") })
        {
            await SeedAllocationAsync(budget.Id, value.Currency, DateTimeOffset.UtcNow, new FundAmount(food, value.Amount));
        }

        // Act
        var result = await Mediator.Send(new GetBudgetQuery(budget.Id));

        // Assert
        result.ShouldSatisfyAllConditions(
            x => x.Funds.Single(f => f.Id == food).Balance.ShouldBe(new Balance([new Money(150, "EUR"), new Money(30, "USD")]), ignoreOrder: true),
            x => x.Funds.Single(f => f.Name == "Rent").Balance.ShouldBeEmpty());
    }

    private async Task<Guid> CreateBudgetOfAnotherUserAsync()
    {
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();

        await MockAuthenticatedUserAsync();
        return budget.Id;
    }

    [Fact]
    public async Task GetBudget_WhenItHasPositions_ShouldReturnThemWithTheirAnnualNetRoi()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (budget, open) = await SeedBudgetWithPositionAsync();
        var cash = budget.Accounts.Single().Id;
        var food = FundId(budget, "Food");
        var closed = await SeedPositionAsync(cash, food, 100, "Shares");
        await ClosePositionAsync(closed, 110);

        // Act
        var result = await Mediator.Send(new GetBudgetQuery(budget.Id));

        // Assert
        result.Positions.Select(x => x with { Payouts = [], EarlierPayouts = [] }).ShouldBe([
            new(open, cash, food, "Bond", PositionDate, new(100, "EUR"), null, null, false, null, null, [], []),
            new(closed, cash, food, "Shares", PositionDate, new(100, "EUR"), 110, PositionDate.AddDays(365), true, null, 10, [], [])]);
        result.AnnualNetRois.ShouldBe([new(cash, "EUR", 10)]);
    }

    [Fact]
    public async Task GetBudget_WhenFundHasOnlyAPosition_ShouldMarkItUsed()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food", "Rent");
        var cash = budget.Accounts.Single().Id;
        var incomeId = await SeedIncomeAsync(cash, amounts: new FundAmount(FundId(budget, "Food"), 100));
        await ClosePositionAsync(await SeedPositionAsync(cash, FundId(budget, "Food")), 100);
        await Mediator.Send(new DeleteAccountTransactionCommand(cash, incomeId));

        // Act
        var result = await Mediator.Send(new GetBudgetQuery(budget.Id));

        // Assert
        result.Funds.Select(x => (x.Name, x.IsUsed)).ShouldBe([("Food", true), ("Rent", false)]);
    }

    [Fact]
    public async Task GetBudget_WhenPositionHasPayouts_ShouldReturnBothKinds_And_CountThemInTheAnnualNetRoi()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedFundedBudgetAsync();
        var cash = budget.Accounts.Single().Id;
        var positionId = await Mediator.Send(new CreatePositionCommand(
            cash, FundId(budget, "Food"), "Bond", PositionDate, new(100, "EUR"), [new(PositionDate.AddDays(365), 5)]));
        var incomeId = await Mediator.Send(new CreateIncomeCommand(new(5, "EUR"), cash, [], PositionDate.AddDays(730), "Dividend", positionId));

        // Act
        var result = await Mediator.Send(new GetBudgetQuery(budget.Id));

        // Assert
        var position = result.Positions.ShouldHaveSingleItem();
        position.EarlierPayouts.ShouldBe([new(PositionDate.AddDays(365), 5)]);
        position.Payouts.ShouldBe([new(incomeId, cash, PositionDate.AddDays(730), 5)]);
        position.AnnualNetRoi.ShouldBe(5);
        result.AnnualNetRois.ShouldBe([new(cash, "EUR", 5)]);
    }
}
