using System.Text.RegularExpressions;

namespace BudgetManager.E2E;

public class StatisticsTests(StatisticsTests.StatisticsFixture fixture) : IClassFixture<StatisticsTests.StatisticsFixture>
{
    public class StatisticsFixture : PageFixture
    {
        protected override async Task SetUpAsync(IPage page)
        {
            await page.RegisterAndCreateBudgetAsync(zeroBalances: true);
            var budget = await page.GetBudgetAsync();
            var main = budget.AccountId("Main Account");

            await page.AddIncomeAsync(main, 3000, "Salary Stats E2E", budget.DefaultSteps());
            await page.AddExpenseAsync(main, budget.FundId("Food"), 50, "Lunch Stats E2E");
        }
    }

    private IPage Page => fixture.Page;

    private ILocator Row => Page.GetByRole(AriaRole.Region, new() { Name = "Statistics", Exact = true });

    [Fact]
    public async Task Statistics_WhenTransactionsAreFiltered_ShouldShowNetAllocatedAndSpent()
    {
        // Arrange
        await Page.GotoAsync("/dashboard");

        // Act
        await Page.GetByLabel("Search", new() { Exact = true }).FillAsync("Stats E2E");

        // Assert
        await Expect(Row.GetByRole(AriaRole.Group, new() { Name = "Net", Exact = true })).ToContainTextAsync("+2,950.00");
        await Expect(Row.GetByRole(AriaRole.Group, new() { Name = "Allocated", Exact = true })).ToContainTextAsync("+3,000.00");
        await Expect(Row.GetByRole(AriaRole.Group, new() { Name = "Spent", Exact = true })).ToContainTextAsync("−50.00");
        await Expect(Row.GetByText(new Regex("[€$£]|zł"))).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task Statistics_WhenTransactionsAreFiltered_ShouldNotScrollSideways()
    {
        // Arrange
        await Page.GotoAsync("/dashboard");

        // Act
        await Page.GetByLabel("Search", new() { Exact = true }).FillAsync("Stats E2E");

        // Assert
        await Expect(Row.GetByRole(AriaRole.Group, new() { Name = "Net", Exact = true })).ToBeVisibleAsync();
        await Page.ExpectNoHorizontalScrollAsync();
    }
}
