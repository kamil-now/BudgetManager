using BudgetManager.Application.Commands;
using BudgetManager.Application.Models;
using BudgetManager.Application.Queries;
using BudgetManager.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class GetLedgerStatisticsTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    [Fact]
    public async Task GetLedgerStatistics_WhenTransferIsWithinLedger_ShouldExcludeIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();
        var source = ledger.Accounts.Single().Id;
        var target = await SeedAccountAsync(ledger.Id);
        await Mediator.Send(new CreateAccountTransferCommand(source, target, new(100, "PLN"), DateTimeOffset.UtcNow, null));

        // Act
        var statistics = await Mediator.Send(new GetLedgerStatisticsQuery(ledger.Id, new()));

        // Assert
        statistics.ShouldNotBeNull();
        statistics.TotalIncome.ShouldBeEmpty();
        statistics.TotalExpense.ShouldBeEmpty();
    }

    [Fact]
    public async Task GetLedgerStatistics_WhenTransferLeavesLedger_ShouldCountExpenseInSourceLedger()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var sourceLedger = await SeedLedgerAsync();
        var targetLedger = await SeedLedgerAsync();
        var source = sourceLedger.Accounts.Single().Id;
        var target = targetLedger.Accounts.Single().Id;
        await Mediator.Send(new CreateAccountTransferCommand(source, target, new(100, "PLN"), DateTimeOffset.UtcNow, null));

        // Act
        var statistics = await Mediator.Send(new GetLedgerStatisticsQuery(sourceLedger.Id, new()));

        // Assert
        statistics.ShouldNotBeNull();
        statistics.TotalExpense["PLN"].Total.ShouldBe(-100);
        statistics.TotalIncome.ShouldBeEmpty();
    }

    [Fact]
    public async Task GetLedgerStatistics_WhenTransferEntersLedger_ShouldCountIncomeInTargetLedger()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var sourceLedger = await SeedLedgerAsync();
        var targetLedger = await SeedLedgerAsync();
        var source = sourceLedger.Accounts.Single().Id;
        var target = targetLedger.Accounts.Single().Id;
        await Mediator.Send(new CreateAccountTransferCommand(source, target, new(100, "PLN"), DateTimeOffset.UtcNow, null));

        // Act
        var statistics = await Mediator.Send(new GetLedgerStatisticsQuery(targetLedger.Id, new()));

        // Assert
        statistics.ShouldNotBeNull();
        statistics.TotalIncome["PLN"].Total.ShouldBe(100);
        statistics.TotalExpense.ShouldBeEmpty();
    }

    [Fact]
    public async Task GetLedgerStatistics_WhenMoneyIsAllocatedToFunds_ShouldCountOnlyAccountTransactions()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        var cash = ledger.Accounts.Single().Id;
        var food = FundId(ledger, "Food");
        await SeedIncomeAsync(cash, amounts: new FundAmount(food, 100));
        await SeedAllocationAsync(ledger.Id, "EUR", DateTimeOffset.UtcNow, new FundAmount(food, 30));

        // Act
        var statistics = await Mediator.Send(new GetLedgerStatisticsQuery(ledger.Id, new()));

        // Assert
        statistics.ShouldNotBeNull();
        statistics.TotalIncome["EUR"].Total.ShouldBe(100);
        statistics.TotalExpense.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public async Task GetLedgerStatistics_WhenInitialBalanceIsRenamed_ShouldStillFilterItByKind(bool includeInitialBalance, int expectedIncomeCurrencies)
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();
        var accountId = await SeedAccountAsync(ledger.Id, initialBalance: 100);
        await Mediator.Send(new UpdateInitialBalanceCommand(accountId, new(100, "EUR"), "renamed"));

        // Act
        var statistics = await Mediator.Send(new GetLedgerStatisticsQuery(ledger.Id, new() { IncludeInitialBalance = includeInitialBalance }));

        // Assert
        statistics.ShouldNotBeNull();
        statistics.TotalIncome.Count.ShouldBe(expectedIncomeCurrencies);
    }

    [Fact]
    public async Task GetLedgerStatistics_WhenIncomeIsAllocatedToFund_ShouldCountAllocatedAndEnding()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        await IncomeAsync(ledger, January, ("Food", 30));

        // Act
        var statistics = await Mediator.Send(new GetLedgerStatisticsQuery(ledger.Id, new()));

        // Assert
        FlowsOf(statistics, "Food")["EUR"].ShouldBe(new LedgerStatisticsDTO.FundFlow(Allocated: 30, Spent: 0, NetChange: 30, Ending: 30));
    }

    [Fact]
    public async Task GetLedgerStatistics_WhenAllocationIsBeforeFrom_ShouldOnlyCountItInEnding()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        await IncomeAsync(ledger, January, ("Food", 30));

        // Act
        var statistics = await Mediator.Send(new GetLedgerStatisticsQuery(ledger.Id, new() { From = March }));

        // Assert
        FlowsOf(statistics, "Food")["EUR"].ShouldBe(new LedgerStatisticsDTO.FundFlow(Allocated: 0, Spent: 0, NetChange: 0, Ending: 30));
    }

    [Fact]
    public async Task GetLedgerStatistics_WhenAllocationIsAfterTo_ShouldNotCountIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        await IncomeAsync(ledger, March, ("Food", 30));

        // Act
        var statistics = await Mediator.Send(new GetLedgerStatisticsQuery(ledger.Id, new() { To = January }));

        // Assert
        FlowsOf(statistics, "Food").ShouldBeEmpty();
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 100)]
    public async Task GetLedgerStatistics_WhenAllocationIsInitial_ShouldCountItByIncludeInitialBalance(bool includeInitialBalance, decimal expectedAllocated)
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (ledger, _) = await SeedLedgerWithInitialAllocationAsync();

        // Act
        var statistics = await Mediator.Send(new GetLedgerStatisticsQuery(ledger.Id, new() { IncludeInitialBalance = includeInitialBalance }));

        // Assert
        var flow = FlowsOf(statistics, "Food")["EUR"];
        flow.Allocated.ShouldBe(expectedAllocated);
        flow.Ending.ShouldBe(100);
    }

    [Fact]
    public async Task GetLedgerStatistics_WhenExpenseIsPaidFromFund_ShouldCountSpent()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        await IncomeAsync(ledger, January, ("Food", 30));
        await SeedExpenseAsync(ledger.Accounts.Single().Id, FundId(ledger, "Food"), 12, February);

        // Act
        var statistics = await Mediator.Send(new GetLedgerStatisticsQuery(ledger.Id, new()));

        // Assert
        FlowsOf(statistics, "Food")["EUR"].ShouldBe(new LedgerStatisticsDTO.FundFlow(Allocated: 30, Spent: -12, NetChange: 18, Ending: 18));
    }

    [Fact]
    public async Task GetLedgerStatistics_WhenAllocationMovesMoneyBetweenFunds_ShouldCountItAsAllocatedNotSpent()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent");
        await IncomeAsync(ledger, January, ("Food", 30));
        await SeedAllocationAsync(ledger.Id, "EUR", February, new(FundId(ledger, "Food"), -10), new(FundId(ledger, "Rent"), 10));

        // Act
        var statistics = await Mediator.Send(new GetLedgerStatisticsQuery(ledger.Id, new()));

        // Assert
        FlowsOf(statistics, "Food")["EUR"].ShouldBe(new LedgerStatisticsDTO.FundFlow(Allocated: 20, Spent: 0, NetChange: 20, Ending: 20));
        FlowsOf(statistics, "Rent")["EUR"].ShouldBe(new LedgerStatisticsDTO.FundFlow(Allocated: 10, Spent: 0, NetChange: 10, Ending: 10));
    }

    [Fact]
    public async Task GetLedgerStatistics_WhenArchivedAccountAndFundHaveNoFigures_ShouldLeaveThemOut()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent");
        var budget = ledger.Budgets.Single();
        await SeedAccountAsync(ledger.Id, isArchived: true);
        await Mediator.Send(new UpdateBudgetCommand(budget.Id, budget.Name,
            [new UpdateFundDTO(FundId(ledger, "Food"), "Food"), new UpdateFundDTO(FundId(ledger, "Rent"), "Rent", IsArchived: true)]));

        // Act
        var statistics = await Mediator.Send(new GetLedgerStatisticsQuery(ledger.Id, new()));

        // Assert
        statistics.ShouldNotBeNull();
        statistics.Accounts.Select(x => x.Name).ShouldBe(["Cash"]);
        statistics.Budgets.Single().Funds.Select(x => x.Name).ShouldBe(["Food"]);
    }

    [Fact]
    public async Task GetLedgerStatistics_WhenArchivedFundHoldsMoney_ShouldListIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        var budget = ledger.Budgets.Single();
        await IncomeAsync(ledger, January, ("Food", 30));
        await Mediator.Send(new UpdateBudgetCommand(budget.Id, budget.Name, [new UpdateFundDTO(FundId(ledger, "Food"), "Food", IsArchived: true)]));

        // Act
        var statistics = await Mediator.Send(new GetLedgerStatisticsQuery(ledger.Id, new()));

        // Assert
        FlowsOf(statistics, "Food")["EUR"].Ending.ShouldBe(30);
    }

    [Fact]
    public async Task GetLedgerStatistics_WhenPaidExpenseIsBeforeFrom_ShouldOnlyLowerEnding()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        await IncomeAsync(ledger, January, ("Food", 30));
        await SeedExpenseAsync(ledger.Accounts.Single().Id, FundId(ledger, "Food"), 12, February);

        // Act
        var statistics = await Mediator.Send(new GetLedgerStatisticsQuery(ledger.Id, new() { From = March }));

        // Assert
        FlowsOf(statistics, "Food")["EUR"].ShouldBe(new LedgerStatisticsDTO.FundFlow(Allocated: 0, Spent: 0, NetChange: 0, Ending: 18));
    }

    [Fact]
    public async Task GetLedgerStatistics_WhenExpenseIsPaidFromFund_ShouldStillCountItInTotalExpense()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        await IncomeAsync(ledger, January, ("Food", 30));
        await SeedExpenseAsync(ledger.Accounts.Single().Id, FundId(ledger, "Food"), 12, February);

        // Act
        var statistics = await Mediator.Send(new GetLedgerStatisticsQuery(ledger.Id, new()));

        // Assert
        statistics.ShouldNotBeNull();
        statistics.TotalExpense["EUR"].Total.ShouldBe(-12);
    }

    [Fact]
    public async Task GetLedgerStatistics_WhenBudgetHasSeveralFunds_ShouldSumThemInBudgetTotals()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent");
        await IncomeAsync(ledger, January, ("Food", 30), ("Rent", 20));

        // Act
        var statistics = await Mediator.Send(new GetLedgerStatisticsQuery(ledger.Id, new()));

        // Assert
        statistics.ShouldNotBeNull();
        statistics.Budgets.Single().Totals["EUR"].ShouldBe(new LedgerStatisticsDTO.FundFlow(Allocated: 50, Spent: 0, NetChange: 50, Ending: 50));
    }

    [Fact]
    public async Task GetLedgerStatistics_WhenLedgerHasSeveralBudgets_ShouldSumThemInFundTotals()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledgerId = await Mediator.Send(new CreateLedgerCommand(
            $"Ledger {Guid.NewGuid()}",
            [new CreateBudgetDTO("Home", [new CreateFundDTO("Rent")]), new CreateBudgetDTO("Daily", [new CreateFundDTO("Food")])],
            [new CreateAccountDTO(new(0, "EUR"), "Cash")]));
        var ledger = await Mediator.Send(new GetLedgerQuery(ledgerId));
        await IncomeAsync(ledger, January, ("Food", 30), ("Rent", 20));

        // Act
        var statistics = await Mediator.Send(new GetLedgerStatisticsQuery(ledgerId, new()));

        // Assert
        statistics.ShouldNotBeNull();
        statistics.FundTotals["EUR"].ShouldBe(new LedgerStatisticsDTO.FundFlow(Allocated: 50, Spent: 0, NetChange: 50, Ending: 50));
    }

    [Fact]
    public async Task GetLedgerStatistics_WhenFundHasSeveralCurrencies_ShouldKeepThemSeparate()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        await IncomeAsync(ledger, January, ("Food", 30));
        await SeedAllocationAsync(ledger.Id, "USD", January, new FundAmount(FundId(ledger, "Food"), 20));

        // Act
        var statistics = await Mediator.Send(new GetLedgerStatisticsQuery(ledger.Id, new()));

        // Assert
        var flows = FlowsOf(statistics, "Food");
        flows["EUR"].Allocated.ShouldBe(30);
        flows["USD"].Allocated.ShouldBe(20);
    }

    [Fact]
    public async Task GetLedgerStatistics_WhenFundHasNoTransactions_ShouldListItWithEmptyFlows()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");

        // Act
        var statistics = await Mediator.Send(new GetLedgerStatisticsQuery(ledger.Id, new()));

        // Assert
        statistics.ShouldNotBeNull();
        statistics.Budgets.Single().Funds.Single().Flows.ShouldBeEmpty();
        statistics.Budgets.Single().Totals.ShouldBeEmpty();
        statistics.FundTotals.ShouldBeEmpty();
    }

    [Fact]
    public async Task GetLedgerStatistics_WhenLedgerHasSeveralBudgetsAndFunds_ShouldOrderBudgetsAndFundsBySequence()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledgerId = await Mediator.Send(new CreateLedgerCommand(
            $"Ledger {Guid.NewGuid()}",
            [new CreateBudgetDTO("Home", [new CreateFundDTO("Rent"), new CreateFundDTO("Bills")]), new CreateBudgetDTO("Daily", [new CreateFundDTO("Food")])],
            [new CreateAccountDTO(new(0, "EUR"), "Cash")]));

        // Act
        var statistics = await Mediator.Send(new GetLedgerStatisticsQuery(ledgerId, new()));

        // Assert
        statistics.ShouldNotBeNull();
        statistics.Budgets.Select(x => x.Name).ShouldBe(["Home", "Daily"]);
        statistics.Budgets.First().Funds.Select(x => x.Name).ShouldBe(["Rent", "Bills"]);
    }

    [Fact]
    public async Task GetLedgerStatistics_WhenLedgerHasSeveralAccounts_ShouldListThemInTheirOrder()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledgerId = await Mediator.Send(new CreateLedgerCommand(
            $"Ledger {Guid.NewGuid()}",
            [new CreateBudgetDTO("Budget", [new CreateFundDTO("Food")])],
            [new CreateAccountDTO(new(0, "EUR"), "Savings"), new CreateAccountDTO(new(0, "EUR"), "Cash")]));

        // Act
        var statistics = await Mediator.Send(new GetLedgerStatisticsQuery(ledgerId, new()));

        // Assert
        statistics.ShouldNotBeNull();
        statistics.Accounts.Select(x => x.Name).ShouldBe(["Savings", "Cash"]);
    }

    private static readonly DateTimeOffset January = new(2025, 1, 10, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset February = new(2025, 2, 10, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset March = new(2025, 3, 10, 12, 0, 0, TimeSpan.Zero);

    private static Dictionary<string, LedgerStatisticsDTO.FundFlow> FlowsOf(LedgerStatisticsDTO? statistics, string fund)
        => statistics.ShouldNotBeNull().Budgets.SelectMany(x => x.Funds).Single(x => x.Name == fund).Flows;

    private Task<Guid> IncomeAsync(LedgerDTO ledger, DateTimeOffset date, params (string Fund, decimal Amount)[] allocations)
        => SeedIncomeAsync(ledger.Accounts.Single().Id, date, [.. allocations.Select(x => new FundAmount(FundId(ledger, x.Fund), x.Amount))]);
}
