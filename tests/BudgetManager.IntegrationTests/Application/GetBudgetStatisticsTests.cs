using BudgetManager.Application.Commands;
using BudgetManager.Application.Models;
using BudgetManager.Application.Queries;
using BudgetManager.Domain.Models;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class GetBudgetStatisticsTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    [Fact]
    public async Task GetBudgetStatistics_WhenTransferIsWithinBudget_ShouldExcludeIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();
        var source = budget.Accounts.Single().Id;
        var target = await SeedAccountAsync(budget.Id);
        await Mediator.Send(new CreateAccountTransferCommand(source, target, new(100, "PLN"), DateTimeOffset.UtcNow, null));

        // Act
        var statistics = await Mediator.Send(new GetBudgetStatisticsQuery(budget.Id, new()));

        // Assert
        statistics.ShouldNotBeNull();
        statistics.TotalIncome.ShouldBeEmpty();
        statistics.TotalExpense.ShouldBeEmpty();
    }

    [Fact]
    public async Task GetBudgetStatistics_WhenMoneyIsAllocatedToFunds_ShouldCountOnlyAccountTransactions()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");
        var cash = budget.Accounts.Single().Id;
        var food = FundId(budget, "Food");
        await SeedIncomeAsync(cash, amounts: new FundAmount(food, 100));
        await SeedAllocationAsync(budget.Id, "EUR", DateTimeOffset.UtcNow, new FundAmount(food, 30));

        // Act
        var statistics = await Mediator.Send(new GetBudgetStatisticsQuery(budget.Id, new()));

        // Assert
        statistics.ShouldNotBeNull();
        statistics.TotalIncome["EUR"].Total.ShouldBe(100);
        statistics.TotalExpense.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public async Task GetBudgetStatistics_WhenInitialBalanceIsRenamed_ShouldStillFilterItByKind(bool includeInitialBalance, int expectedIncomeCurrencies)
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();
        var accountId = await SeedAccountAsync(budget.Id, initialBalance: 100);
        await Mediator.Send(new UpdateInitialBalanceCommand(await InitialBalanceIdAsync(accountId), accountId, new(100, "EUR"), "renamed"));

        // Act
        var statistics = await Mediator.Send(new GetBudgetStatisticsQuery(budget.Id, new() { IncludeInitialBalance = includeInitialBalance }));

        // Assert
        statistics.ShouldNotBeNull();
        statistics.TotalIncome.Count.ShouldBe(expectedIncomeCurrencies);
    }

    [Fact]
    public async Task GetBudgetStatistics_WhenIncomeIsAllocatedToFund_ShouldCountAllocatedAndEnding()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");
        await IncomeAsync(budget, January, ("Food", 30));

        // Act
        var statistics = await Mediator.Send(new GetBudgetStatisticsQuery(budget.Id, new()));

        // Assert
        FlowsOf(statistics, "Food")["EUR"].ShouldBe(new BudgetStatisticsDTO.FundFlow(Allocated: 30, Spent: 0, NetChange: 30, Ending: 30));
    }

    [Fact]
    public async Task GetBudgetStatistics_WhenAllocationIsBeforeFrom_ShouldOnlyCountItInEnding()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");
        await IncomeAsync(budget, January, ("Food", 30));

        // Act
        var statistics = await Mediator.Send(new GetBudgetStatisticsQuery(budget.Id, new() { From = March }));

        // Assert
        FlowsOf(statistics, "Food")["EUR"].ShouldBe(new BudgetStatisticsDTO.FundFlow(Allocated: 0, Spent: 0, NetChange: 0, Ending: 30));
    }

    [Fact]
    public async Task GetBudgetStatistics_WhenAllocationIsAfterTo_ShouldNotCountIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");
        await IncomeAsync(budget, March, ("Food", 30));

        // Act
        var statistics = await Mediator.Send(new GetBudgetStatisticsQuery(budget.Id, new() { To = January }));

        // Assert
        FlowsOf(statistics, "Food").ShouldBeEmpty();
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 100)]
    public async Task GetBudgetStatistics_WhenAllocationIsInitial_ShouldCountItByIncludeInitialBalance(bool includeInitialBalance, decimal expectedAllocated)
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (budget, _) = await SeedBudgetWithInitialAllocationAsync();

        // Act
        var statistics = await Mediator.Send(new GetBudgetStatisticsQuery(budget.Id, new() { IncludeInitialBalance = includeInitialBalance }));

        // Assert
        var flow = FlowsOf(statistics, "Food")["EUR"];
        flow.Allocated.ShouldBe(expectedAllocated);
        flow.Ending.ShouldBe(100);
    }

    [Fact]
    public async Task GetBudgetStatistics_WhenExpenseIsPaidFromFund_ShouldCountSpent()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");
        await IncomeAsync(budget, January, ("Food", 30));
        await SeedExpenseAsync(budget.Accounts.Single().Id, FundId(budget, "Food"), 12, February);

        // Act
        var statistics = await Mediator.Send(new GetBudgetStatisticsQuery(budget.Id, new()));

        // Assert
        FlowsOf(statistics, "Food")["EUR"].ShouldBe(new BudgetStatisticsDTO.FundFlow(Allocated: 30, Spent: -12, NetChange: 18, Ending: 18));
    }

    [Fact]
    public async Task GetBudgetStatistics_WhenAllocationMovesMoneyBetweenFunds_ShouldCountItAsAllocatedNotSpent()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food", "Rent");
        await IncomeAsync(budget, January, ("Food", 30));
        await SeedAllocationAsync(budget.Id, "EUR", February, new(FundId(budget, "Food"), -10), new(FundId(budget, "Rent"), 10));

        // Act
        var statistics = await Mediator.Send(new GetBudgetStatisticsQuery(budget.Id, new()));

        // Assert
        FlowsOf(statistics, "Food")["EUR"].ShouldBe(new BudgetStatisticsDTO.FundFlow(Allocated: 20, Spent: 0, NetChange: 20, Ending: 20));
        FlowsOf(statistics, "Rent")["EUR"].ShouldBe(new BudgetStatisticsDTO.FundFlow(Allocated: 10, Spent: 0, NetChange: 10, Ending: 10));
    }

    [Fact]
    public async Task GetBudgetStatistics_WhenArchivedAccountAndFundHaveNoFigures_ShouldLeaveThemOut()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food", "Rent");
        await SeedAccountAsync(budget.Id, isArchived: true);
        await ArchiveFundAsync(budget, "Rent");

        // Act
        var statistics = await Mediator.Send(new GetBudgetStatisticsQuery(budget.Id, new()));

        // Assert
        statistics.ShouldNotBeNull();
        statistics.Accounts.Select(x => x.Name).ShouldBe(["Cash"]);
        statistics.Funds.Select(x => x.Name).ShouldBe(["Food"]);
    }

    [Fact]
    public async Task GetBudgetStatistics_WhenArchivedFundHoldsMoney_ShouldListIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");
        await IncomeAsync(budget, January, ("Food", 30));
        await ArchiveFundAsync(budget, "Food");

        // Act
        var statistics = await Mediator.Send(new GetBudgetStatisticsQuery(budget.Id, new()));

        // Assert
        FlowsOf(statistics, "Food")["EUR"].Ending.ShouldBe(30);
    }

    [Fact]
    public async Task GetBudgetStatistics_WhenPaidExpenseIsBeforeFrom_ShouldOnlyLowerEnding()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");
        await IncomeAsync(budget, January, ("Food", 30));
        await SeedExpenseAsync(budget.Accounts.Single().Id, FundId(budget, "Food"), 12, February);

        // Act
        var statistics = await Mediator.Send(new GetBudgetStatisticsQuery(budget.Id, new() { From = March }));

        // Assert
        FlowsOf(statistics, "Food")["EUR"].ShouldBe(new BudgetStatisticsDTO.FundFlow(Allocated: 0, Spent: 0, NetChange: 0, Ending: 18));
    }

    [Fact]
    public async Task GetBudgetStatistics_WhenExpenseIsPaidFromFund_ShouldStillCountItInTotalExpense()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");
        await IncomeAsync(budget, January, ("Food", 30));
        await SeedExpenseAsync(budget.Accounts.Single().Id, FundId(budget, "Food"), 12, February);

        // Act
        var statistics = await Mediator.Send(new GetBudgetStatisticsQuery(budget.Id, new()));

        // Assert
        statistics.ShouldNotBeNull();
        statistics.TotalExpense["EUR"].Total.ShouldBe(-12);
    }

    [Fact]
    public async Task GetBudgetStatistics_WhenBudgetHasSeveralFunds_ShouldSumThemInFundTotals()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food", "Rent");
        await IncomeAsync(budget, January, ("Food", 30), ("Rent", 20));

        // Act
        var statistics = await Mediator.Send(new GetBudgetStatisticsQuery(budget.Id, new()));

        // Assert
        statistics.ShouldNotBeNull();
        statistics.FundTotals["EUR"].ShouldBe(new BudgetStatisticsDTO.FundFlow(Allocated: 50, Spent: 0, NetChange: 50, Ending: 50));
    }

    [Fact]
    public async Task GetBudgetStatistics_WhenFundHasSeveralCurrencies_ShouldKeepThemSeparate()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");
        await IncomeAsync(budget, January, ("Food", 30));
        await SeedAllocationAsync(budget.Id, "USD", January, new FundAmount(FundId(budget, "Food"), 20));

        // Act
        var statistics = await Mediator.Send(new GetBudgetStatisticsQuery(budget.Id, new()));

        // Assert
        var flows = FlowsOf(statistics, "Food");
        flows["EUR"].Allocated.ShouldBe(30);
        flows["USD"].Allocated.ShouldBe(20);
    }

    [Fact]
    public async Task GetBudgetStatistics_WhenFundHasNoTransactions_ShouldListItWithEmptyFlows()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");

        // Act
        var statistics = await Mediator.Send(new GetBudgetStatisticsQuery(budget.Id, new()));

        // Assert
        statistics.ShouldNotBeNull();
        statistics.Funds.Single().Flows.ShouldBeEmpty();
        statistics.FundTotals.ShouldBeEmpty();
    }

    [Fact]
    public async Task GetBudgetStatistics_WhenBudgetHasSeveralFunds_ShouldOrderThemBySequence()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budgetId = await Mediator.Send(new CreateBudgetCommand(
            $"Budget {Guid.NewGuid()}",
            [new CreateFundDTO("Rent"), new CreateFundDTO("Bills"), new CreateFundDTO("Food")],
            [new CreateAccountDTO(new(0, "EUR"), "Cash")]));

        // Act
        var statistics = await Mediator.Send(new GetBudgetStatisticsQuery(budgetId, new()));

        // Assert
        statistics.ShouldNotBeNull();
        statistics.Funds.Select(x => x.Name).ShouldBe(["Rent", "Bills", "Food"]);
    }

    [Fact]
    public async Task GetBudgetStatistics_WhenBudgetHasSeveralAccounts_ShouldListThemInTheirOrder()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budgetId = await Mediator.Send(new CreateBudgetCommand(
            $"Budget {Guid.NewGuid()}",
            [new CreateFundDTO("Food")],
            [new CreateAccountDTO(new(0, "EUR"), "Savings"), new CreateAccountDTO(new(0, "EUR"), "Cash")]));

        // Act
        var statistics = await Mediator.Send(new GetBudgetStatisticsQuery(budgetId, new()));

        // Assert
        statistics.ShouldNotBeNull();
        statistics.Accounts.Select(x => x.Name).ShouldBe(["Savings", "Cash"]);
    }

    private static readonly DateTimeOffset January = new(2025, 1, 10, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset February = new(2025, 2, 10, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset March = new(2025, 3, 10, 12, 0, 0, TimeSpan.Zero);

    private static Dictionary<string, BudgetStatisticsDTO.FundFlow> FlowsOf(BudgetStatisticsDTO? statistics, string fund)
        => statistics.ShouldNotBeNull().Funds.Single(x => x.Name == fund).Flows;

    private Task<Guid> IncomeAsync(BudgetDTO budget, DateTimeOffset date, params (string Fund, decimal Amount)[] allocations)
        => SeedIncomeAsync(budget.Accounts.Single().Id, date, [.. allocations.Select(x => new FundAmount(FundId(budget, x.Fund), x.Amount))]);
}
