using System.Text.RegularExpressions;

namespace BudgetManager.E2E;

public class StatisticsTests(StatisticsTests.StatisticsFixture fixture) : IClassFixture<StatisticsTests.StatisticsFixture>
{
    public class StatisticsFixture : PageFixture
    {
        protected override async Task SetUpAsync(IPage page)
        {
            await page.RegisterAndCreateLedgerAsync(zeroBalances: true);
            var ledger = await page.GetLedgerAsync();
            var main = ledger.AccountId("Main Account");

            await page.AddIncomeAsync(main, 3000, "Salary Stats E2E", ledger.MainBudget.DefaultSteps());
            await page.AddExpenseAsync(main, ledger.MainBudget.FundId("Food"), 50, "Lunch Stats E2E");
        }
    }

    private IPage Page => fixture.Page;

    [Fact]
    public async Task Statistics_WhenOpened_ShouldShowFundChartAndBalances()
    {
        // Act
        await Page.GotoAsync("/statistics");

        // Assert
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "By fund", Exact = true })).ToBeVisibleAsync();
        var balances = Page.GetByRole(AriaRole.Region, new() { Name = "Fund balances" });
        await Expect(balances).ToBeVisibleAsync();
        await Expect(balances.GetByRole(AriaRole.Rowheader, new() { Name = "Main budget" })).ToBeVisibleAsync();
        var food = balances.GetByRole(AriaRole.Row).Filter(new() { Has = Page.GetByRole(AriaRole.Rowheader, new() { Name = "Food", Exact = true }) });
        await Expect(food).ToContainTextAsync("+600.00");
        await Expect(food).ToContainTextAsync("−50.00");
        await Expect(food).ToContainTextAsync("550.00");
        await Expect(food).ToContainTextAsync("EUR");
        await Expect(Page.GetByRole(AriaRole.Main).GetByText(new Regex("[€$£]|zł"))).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task Chart_WhenOpened_ShouldDescribeSameFundFigures()
    {
        // Act
        await Page.GotoAsync("/statistics");

        // Assert
        var chart = Page.GetByRole(AriaRole.Img, new() { NameRegex = new Regex(@"^By fund\.") });
        await Expect(chart).ToHaveAttributeAsync("aria-label", new Regex(@"Food.*allocated.*600\.00.*EUR.*spent"));
    }

    [Fact]
    public async Task Statistics_WhenOpened_ShouldNotScrollSideways()
    {
        // Act
        await Page.GotoAsync("/statistics");

        // Assert
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Fund balances" })).ToBeVisibleAsync();
        await Page.ExpectNoHorizontalScrollAsync();
    }
}
