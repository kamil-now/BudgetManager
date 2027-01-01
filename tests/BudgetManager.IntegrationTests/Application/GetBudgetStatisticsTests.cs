using BudgetManager.Application.Commands;
using BudgetManager.Application.Models;
using BudgetManager.Application.Queries;
using BudgetManager.Application.Validators;
using BudgetManager.Domain.Models;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class GetBudgetStatisticsTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    [Fact]
    public async Task GetBudgetStatistics_WhenBudgetHasIncomeAndExpense_ShouldSumThemInNetByCurrency()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");
        await IncomeAsync(budget, January, ("Food", 30));
        await SeedExpenseAsync(budget.Accounts.Single().Id, FundId(budget, "Food"), 12, February);
        await SeedAccountAsync(budget.Id, initialBalance: 5);

        // Act
        var statistics = await StatisticsAsync(budget.Id, new());

        // Assert
        statistics.Net.ShouldBe(new Dictionary<string, decimal> { ["EUR"] = 23 });
    }

    [Fact]
    public async Task GetBudgetStatistics_WhenTransferIsWithinBudget_ShouldNotChangeNet()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();
        var source = budget.Accounts.Single().Id;
        var target = await SeedAccountAsync(budget.Id);
        await Mediator.Send(new CreateAccountTransferCommand(source, target, new(100, "EUR"), January, null));

        // Act
        var statistics = await StatisticsAsync(budget.Id, new());

        // Assert
        statistics.Net.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(true, -100)]
    [InlineData(false, 100)]
    public async Task GetBudgetStatistics_WhenTransferAccountIsPicked_ShouldCountItsLegInNet(bool pickSource, decimal expected)
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();
        var source = budget.Accounts.Single().Id;
        var target = await SeedAccountAsync(budget.Id);
        await Mediator.Send(new CreateAccountTransferCommand(source, target, new(100, "EUR"), January, null));

        // Act
        var statistics = await StatisticsAsync(budget.Id, new() { AccountId = pickSource ? source : target });

        // Assert
        statistics.Net["EUR"].ShouldBe(expected);
    }

    [Fact]
    public async Task GetBudgetStatistics_WhenCurrencyIsExchanged_ShouldCountBothSidesInNet()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();
        var source = budget.Accounts.Single().Id;
        var target = await SeedAccountAsync(budget.Id);
        await Mediator.Send(new CreateCurrencyExchangeCommand(source, target, new(33, "USD"), new(30, "EUR"), January, null));

        // Act
        var statistics = await StatisticsAsync(budget.Id, new());

        // Assert
        statistics.Net.ShouldBe(new Dictionary<string, decimal> { ["EUR"] = -30, ["USD"] = 33 }, ignoreOrder: true);
    }

    [Theory]
    [InlineData(true, "EUR", -30)]
    [InlineData(false, "USD", 33)]
    public async Task GetBudgetStatistics_WhenExchangeAccountIsPicked_ShouldCountOneSideInNet(bool pickSource, string currency, decimal expected)
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();
        var source = budget.Accounts.Single().Id;
        var target = await SeedAccountAsync(budget.Id);
        await Mediator.Send(new CreateCurrencyExchangeCommand(source, target, new(33, "USD"), new(30, "EUR"), January, null));

        // Act
        var statistics = await StatisticsAsync(budget.Id, new() { AccountId = pickSource ? source : target });

        // Assert
        statistics.Net.ShouldBe(new Dictionary<string, decimal> { [currency] = expected });
    }

    [Fact]
    public async Task GetBudgetStatistics_WhenFromIsNotSet_ShouldIncludeInitialBalance()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (budget, _) = await SeedBudgetWithInitialAllocationAsync();

        // Act
        var statistics = await StatisticsAsync(budget.Id, new());

        // Assert
        statistics.Net["EUR"].ShouldBe(100);
    }

    [Fact]
    public async Task GetBudgetStatistics_WhenFromIsSet_ShouldExcludeInitialBalance()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (budget, _) = await SeedBudgetWithInitialAllocationAsync();

        // Act
        var statistics = await StatisticsAsync(budget.Id, new() { From = January });

        // Assert
        statistics.Net.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(FeedItemType.Income, 150, 0, 100, 0)]
    [InlineData(FeedItemType.Expense, -10, 0, 0, -10)]
    [InlineData(FeedItemType.Transfer, 0, 0, 0, 0)]
    [InlineData(FeedItemType.Exchange, -30, 33, 0, 0)]
    [InlineData(FeedItemType.Allocation, 0, 0, 5, 0)]
    public async Task GetBudgetStatistics_WhenTypeIsPicked_ShouldCountOnlyThatType(FeedItemType type, decimal netEur, decimal netUsd, decimal allocated, decimal spent)
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedEveryTypeAsync();

        // Act
        var statistics = await StatisticsAsync(budget.Id, new() { Types = [type] });

        // Assert
        (statistics.Net.GetValueOrDefault("EUR"), statistics.Net.GetValueOrDefault("USD")).ShouldBe((netEur, netUsd));
        (statistics.Allocated.GetValueOrDefault("EUR"), statistics.Spent.GetValueOrDefault("EUR")).ShouldBe((allocated, spent));
    }

    [Fact]
    public async Task GetBudgetStatistics_WhenFundIsPicked_ShouldCountOnlyItsFlows_And_SumThemInNet()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedEveryTypeAsync();

        // Act
        var statistics = await StatisticsAsync(budget.Id, new() { FundId = FundId(budget, "Food") });

        // Assert
        (statistics.Allocated["EUR"], statistics.Spent["EUR"], statistics.Net["EUR"]).ShouldBe((65, -10, 55));
    }

    [Fact]
    public async Task GetBudgetStatistics_WhenSearchIsSet_ShouldCountOnlyMatchingRows()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedEveryTypeAsync();

        // Act
        var statistics = await StatisticsAsync(budget.Id, new() { Search = "expense" });

        // Assert
        (statistics.Net["EUR"], statistics.Spent["EUR"]).ShouldBe((-10, -10));
        statistics.Allocated.ShouldBeEmpty();
    }

    [Fact]
    public async Task GetBudgetStatistics_WhenMoneyMovesBetweenFunds_ShouldNotChangeAllocated()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food", "Rent");
        await IncomeAsync(budget, January, ("Food", 30));
        await SeedAllocationAsync(budget.Id, "EUR", February, new(FundId(budget, "Food"), -10), new(FundId(budget, "Rent"), 10));

        // Act
        var statistics = await StatisticsAsync(budget.Id, new() { Types = [FeedItemType.Allocation] });

        // Assert
        statistics.Allocated.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("Food", -10)]
    [InlineData("Rent", 10)]
    public async Task GetBudgetStatistics_WhenMoneyMovesBetweenFunds_And_FundIsPicked_ShouldCountSignedAmount(string fund, decimal expected)
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food", "Rent");
        await IncomeAsync(budget, January, ("Food", 30));
        await SeedAllocationAsync(budget.Id, "EUR", February, new(FundId(budget, "Food"), -10), new(FundId(budget, "Rent"), 10));

        // Act
        var statistics = await StatisticsAsync(budget.Id, new() { Types = [FeedItemType.Allocation], FundId = FundId(budget, fund) });

        // Assert
        statistics.Allocated["EUR"].ShouldBe(expected);
    }

    [Fact]
    public async Task GetBudgetStatistics_WhenTypeIsNotDefined_ShouldThrowValidationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();

        // Act & Assert
        await Should.ThrowAsync<ValidationException>(() => StatisticsAsync(budget.Id, new() { Types = [(FeedItemType)99] }));
    }

    private static readonly DateTimeOffset January = new(2025, 1, 10, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset February = new(2025, 2, 10, 12, 0, 0, TimeSpan.Zero);

    private Task<BudgetStatisticsDTO> StatisticsAsync(Guid budgetId, FeedItemFiltersDTO filters)
        => Mediator.Send(new GetBudgetStatisticsQuery(budgetId, filters));

    private async Task<BudgetDTO> SeedEveryTypeAsync()
    {
        var budget = await SeedBudgetAsync("Food", "Rent");
        var cash = budget.Accounts.Single().Id;
        var bank = await SeedAccountAsync(budget.Id, initialBalance: 50);
        await IncomeAsync(budget, January, ("Food", 60), ("Rent", 40));
        await SeedExpenseAsync(cash, FundId(budget, "Food"), 10, February);
        await Mediator.Send(new CreateAccountTransferCommand(cash, bank, new(20, "EUR"), February, null));
        await Mediator.Send(new CreateCurrencyExchangeCommand(cash, bank, new(33, "USD"), new(30, "EUR"), February, null));
        await SeedAllocationAsync(budget.Id, "EUR", February, new FundAmount(FundId(budget, "Food"), 5));
        return budget;
    }

    private Task<Guid> IncomeAsync(BudgetDTO budget, DateTimeOffset date, params (string Fund, decimal Amount)[] allocations)
        => SeedIncomeAsync(budget.Accounts.Single().Id, date, [.. allocations.Select(x => new FundAmount(FundId(budget, x.Fund), x.Amount))]);
}
