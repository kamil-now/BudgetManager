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
            var templates = await page.ApiAsync<List<Item>>("GET", $"/api/ledgers/{await page.LedgerIdAsync()}/allocationTemplates");

            await page.ApiAsync("POST", $"/api/accounts/{main}/transaction", new
            {
                accountId = main,
                value = new { amount = 3000, currency = "EUR" },
                date = TestData.Midnight(),
                title = "Salary Stats E2E",
                allocation = new { templateId = templates[0].Id },
            });
            await page.ApiAsync("POST", $"/api/accounts/{main}/transaction", new
            {
                accountId = main,
                value = new { amount = -50, currency = "EUR" },
                date = TestData.Midnight(),
                title = "Lunch Stats E2E",
                fundId = ledger.MainBudget.FundId("Food"),
            });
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
