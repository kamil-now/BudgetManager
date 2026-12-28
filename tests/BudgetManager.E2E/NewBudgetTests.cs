using System.Text.RegularExpressions;

namespace BudgetManager.E2E;

public class NewBudgetTests(UserFixture fixture) : IClassFixture<UserFixture>
{
    private IPage Page => fixture.Page;
    private ILocator Continue => Page.GetByRole(AriaRole.Button, new() { Name = "Continue" });
    private ILocator CreateBudget => Page.GetByRole(AriaRole.Button, new() { Name = "Create budget" });

    [Fact]
    public async Task CreateBudget_WhenFundIsAdded_ShouldShowItOnDashboard()
    {
        // Arrange
        await Page.GotoAsync("/new-budget");
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Create your budget" })).ToBeVisibleAsync();
        await Continue.ClickAsync();
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Set up your funds" })).ToBeVisibleAsync();
        await Page.GetByRole(AriaRole.Button, new() { Name = "Add fund" }).ClickAsync();
        await Page.GetByLabel("Fund name").Last.FillAsync("Emergency");
        await Continue.ClickAsync();
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Add your accounts" })).ToBeVisibleAsync();
        await Page.FillDefaultBalancesAsync();
        await Continue.ClickAsync();
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Allocate your balances" })).ToBeVisibleAsync();
        await RestInto("EUR: Savings").ClickAsync();

        // Act
        await CreateBudget.ClickAsync();

        // Assert
        await Page.WaitForURLAsync("**/dashboard");
        await Expect(Page.BudgetNav().Locator("[aria-current=\"true\"]")).ToContainTextAsync("Default Budget");
        var funds = Page.Locator("section[aria-labelledby=\"h-funds\"]");
        await Expect(funds.GetByText("Savings", new() { Exact = true })).ToBeVisibleAsync();
        await Expect(funds.GetByText("Emergency", new() { Exact = true })).ToBeVisibleAsync();
        var accounts = Page.Locator("section[aria-labelledby=\"h-accounts\"]");
        await Expect(accounts.GetByText("Cash", new() { Exact = true })).ToBeVisibleAsync();
        await Expect(accounts.GetByText("Main Account")).ToBeVisibleAsync();
        await Expect(Page.GetByRole(AriaRole.Group, new() { Name = "Total EUR", Exact = true })).ToContainTextAsync("6,400.00");
        await Expect(Page.GetByRole(AriaRole.Group, new() { Name = "Unallocated", Exact = true })).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task CreateBudget_WhenNotAllIsAllocated_ShouldBlockUntilItIs()
    {
        // Arrange
        await ToAllocateStepAsync("Allocate Step E2E");
        var eur = Page.GetByRole(AriaRole.Region, new() { NameRegex = new Regex(@"EUR · 6,400\.00\s?EUR to allocate") });
        await Expect(eur).ToBeVisibleAsync();
        await Expect(FundAmount("EUR: Food")).ToHaveValueAsync("");
        await Expect(eur.Locator(".plan-totals")).ToContainTextAsync(new Regex(@"Left\s*6,400\.00\s?EUR"));
        await FundAmount("EUR: Food").FillAsync("600");
        await FundAmount("EUR: Rent").FillAsync("800");
        await FundAmount("EUR: Utilities").FillAsync("200");
        await FundAmount("EUR: Entertainment").FillAsync("960");
        await FundAmount("EUR: Savings").FillAsync("3000");
        await Expect(eur.Locator(".plan-totals")).ToContainTextAsync(new Regex(@"Left\s*840\.00\s?EUR"));

        // Act
        await CreateBudget.ClickAsync();

        // Assert
        await Expect(Page.GetByRole(AriaRole.Alert)).ToHaveTextAsync(new Regex(@"^Allocate all of EUR: 840\.00\s?EUR left\.$"));
        await Page.GetByRole(AriaRole.Button, new() { Name = "Back" }).ClickAsync();
        await Continue.ClickAsync();
        await Expect(FundAmount("EUR: Savings")).ToHaveValueAsync("3000");

        await RestInto("EUR: Savings").ClickAsync();
        await Expect(FundAmount("EUR: Savings")).ToHaveValueAsync("3840");
        await Expect(eur.Locator(".plan-totals")).ToContainTextAsync(new Regex(@"Left\s*0\.00\s?EUR"));

        await CreateBudget.ClickAsync();
        await Page.WaitForURLAsync("**/dashboard");
        await Expect(Page.BudgetNav().Locator("[aria-current=\"true\"]")).ToContainTextAsync("Allocate Step E2E");
        await Expect(Page.GetByRole(AriaRole.Group, new() { Name = "Total EUR", Exact = true })).ToContainTextAsync("6,400.00");
        await Expect(Page.GetByRole(AriaRole.Group, new() { Name = "Unallocated", Exact = true })).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task CreateBudget_WhenCurrencyTotalIsZero_ShouldSkipIt()
    {
        // Arrange
        await ToAllocateStepAsync("Zero Start E2E", async () =>
        {
            var first = Page.GetByRole(AriaRole.List, new() { Name = "Accounts" }).GetByRole(AriaRole.Listitem).First;
            await first.GetByLabel("Currency").SelectOptionAsync("USD");
            await Page.Locator("#a-bal-0").FillAsync("100");
            await Page.Locator("#a-bal-1").FillAsync("0");
            await Page.Locator("#a-bal-2").FillAsync("0");
        });
        await Expect(Page.GetByText(new Regex(@"Nothing to allocate in EUR \(total 0\.00\s?EUR\)\."))).ToBeVisibleAsync();
        var usd = Page.GetByRole(AriaRole.Region, new() { NameRegex = new Regex(@"USD · 100\.00\s?USD to allocate") });
        await Expect(FundAmount("USD: Food")).ToHaveValueAsync("");
        await Expect(usd.Locator(".plan-totals")).ToContainTextAsync(new Regex(@"Left\s*100\.00\s?USD"));

        // Act
        await CreateBudget.ClickAsync();

        // Assert
        await Expect(Page.GetByRole(AriaRole.Alert)).ToHaveTextAsync(new Regex(@"^Allocate all of USD: 100\.00\s?USD left\.$"));
        await RestInto("USD: Food").ClickAsync();
        await Expect(FundAmount("USD: Food")).ToHaveValueAsync("100");
        await CreateBudget.ClickAsync();
        await Page.WaitForURLAsync("**/dashboard");
        await Expect(Page.GetByRole(AriaRole.Group, new() { Name = "Total USD", Exact = true })).ToContainTextAsync("100.00");
    }

    [Fact]
    public async Task RemoveFund_WhenAmountsAreEntered_ShouldKeepAmountsOfOtherFunds()
    {
        // Arrange
        await ToAllocateStepAsync("Remove Fund E2E");
        await FundAmount("EUR: Rent").FillAsync("100");
        await FundAmount("EUR: Utilities").FillAsync("50");
        await FundAmount("EUR: Food").FillAsync("30");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Funds", Exact = true }).ClickAsync();

        // Act
        await Page.GetByRole(AriaRole.Button, new() { Name = "Remove fund" }).Nth(1).ClickAsync();

        // Assert
        await Continue.ClickAsync();
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Add your accounts" })).ToBeVisibleAsync();
        await Continue.ClickAsync();
        await Expect(FundAmount("EUR: Rent")).ToHaveValueAsync("100");
        await Expect(FundAmount("EUR: Food")).ToHaveValueAsync("30");
        await Expect(FundAmount("EUR: Entertainment")).ToHaveValueAsync("");
    }

    private ILocator FundAmount(string label) => Page.GetByLabel(label, new() { Exact = true });

    private ILocator RestInto(string fund) => Page.GetByRole(AriaRole.Button, new() { Name = $"+ remainder into {fund}", Exact = true });

    private async Task ToAllocateStepAsync(string name, Func<Task>? accounts = null)
    {
        await Page.GotoAsync("/new-budget");
        await Page.GetByLabel("Name", new() { Exact = true }).FillAsync(name);
        await Continue.ClickAsync();
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Set up your funds" })).ToBeVisibleAsync();
        await Continue.ClickAsync();
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Add your accounts" })).ToBeVisibleAsync();
        accounts ??= Page.FillDefaultBalancesAsync;
        await accounts();
        await Continue.ClickAsync();
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Allocate your balances" })).ToBeVisibleAsync();
    }
}
