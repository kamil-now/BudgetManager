using System.Text.RegularExpressions;

namespace BudgetManager.E2E;

public class NewLedgerTests(UserFixture fixture) : IClassFixture<UserFixture>
{
    private IPage Page => fixture.Page;
    private ILocator Continue => Page.GetByRole(AriaRole.Button, new() { Name = "Continue" });
    private ILocator CreateLedger => Page.GetByRole(AriaRole.Button, new() { Name = "Create ledger" });

    [Fact]
    public async Task Budgets_WhenSecondIsAddedAndRemoved_ShouldKeepOne()
    {
        // Arrange
        await Page.GotoAsync("/new-ledger");
        await Continue.ClickAsync();
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Set up your budgets" })).ToBeVisibleAsync();
        await Expect(Page.Locator(".budget-card")).ToHaveCountAsync(1);
        await Page.GetByRole(AriaRole.Button, new() { Name = "Add budget" }).ClickAsync();
        await Expect(Page.Locator(".budget-card")).ToHaveCountAsync(2);

        // Act
        await Page.Locator(".budget-card").Nth(1).GetByRole(AriaRole.Button, new() { Name = "Remove budget" }).ClickAsync();

        // Assert
        await Expect(Page.Locator(".budget-card")).ToHaveCountAsync(1);
    }

    [Fact]
    public async Task CreateLedger_WhenMultipleBudgets_ShouldShowThemOnDashboard()
    {
        // Arrange
        await Page.GotoAsync("/new-ledger");
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Create your ledger" })).ToBeVisibleAsync();
        await Continue.ClickAsync();
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Set up your budgets" })).ToBeVisibleAsync();
        await Page.GetByRole(AriaRole.Button, new() { Name = "Add budget" }).ClickAsync();
        var second = Page.Locator(".budget-card").Nth(1);
        await second.Locator("#b-name-1").FillAsync("Savings Plan");
        await second.GetByLabel("Fund name").First.FillAsync("Emergency");
        await Continue.ClickAsync();
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Add your accounts" })).ToBeVisibleAsync();
        await Page.FillDefaultBalancesAsync();
        await Continue.ClickAsync();
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Allocate your balances" })).ToBeVisibleAsync();
        await RestInto("EUR: Main budget / Savings").ClickAsync();

        // Act
        await CreateLedger.ClickAsync();

        // Assert
        await Page.WaitForURLAsync("**/dashboard");
        await Expect(Page.LedgerNav().Locator("[aria-current=\"true\"]")).ToContainTextAsync("Default Ledger");
        var budgets = Page.Locator("section[aria-labelledby=\"h-budgets\"]");
        await Expect(budgets.GetByText("Main budget")).ToBeVisibleAsync();
        await Expect(budgets.GetByText("Savings Plan")).ToBeVisibleAsync();
        var accounts = Page.Locator("section[aria-labelledby=\"h-accounts\"]");
        await Expect(accounts.GetByText("Cash", new() { Exact = true })).ToBeVisibleAsync();
        await Expect(accounts.GetByText("Main Account")).ToBeVisibleAsync();
        await Expect(Page.GetByRole(AriaRole.Group, new() { Name = "Total EUR", Exact = true })).ToContainTextAsync("6,400.00");
        await Expect(Page.GetByRole(AriaRole.Group, new() { Name = "Unallocated", Exact = true })).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task CreateLedger_WhenNotAllIsAllocated_ShouldBlockUntilItIs()
    {
        // Arrange
        await ToAllocateStepAsync("Allocate Step E2E");
        var eur = Page.GetByRole(AriaRole.Region, new() { NameRegex = new Regex(@"EUR · 6,400\.00\s?EUR to allocate") });
        await Expect(eur).ToBeVisibleAsync();
        await Expect(FundAmount("EUR: Main budget / Food")).ToHaveValueAsync("");
        await Expect(eur.Locator(".plan-totals")).ToContainTextAsync(new Regex(@"Left\s*6,400\.00\s?EUR"));
        await FundAmount("EUR: Main budget / Food").FillAsync("600");
        await FundAmount("EUR: Main budget / Rent").FillAsync("800");
        await FundAmount("EUR: Main budget / Utilities").FillAsync("200");
        await FundAmount("EUR: Main budget / Entertainment").FillAsync("960");
        await FundAmount("EUR: Main budget / Savings").FillAsync("3000");
        await Expect(eur.Locator(".plan-totals")).ToContainTextAsync(new Regex(@"Left\s*840\.00\s?EUR"));

        // Act
        await CreateLedger.ClickAsync();

        // Assert
        await Expect(Page.GetByRole(AriaRole.Alert)).ToHaveTextAsync(new Regex(@"^Allocate all of EUR: 840\.00\s?EUR left\.$"));
        await Page.GetByRole(AriaRole.Button, new() { Name = "Back" }).ClickAsync();
        await Continue.ClickAsync();
        await Expect(FundAmount("EUR: Main budget / Savings")).ToHaveValueAsync("3000");

        await RestInto("EUR: Main budget / Savings").ClickAsync();
        await Expect(FundAmount("EUR: Main budget / Savings")).ToHaveValueAsync("3840");
        await Expect(eur.Locator(".plan-totals")).ToContainTextAsync(new Regex(@"Left\s*0\.00\s?EUR"));

        await CreateLedger.ClickAsync();
        await Page.WaitForURLAsync("**/dashboard");
        await Expect(Page.LedgerNav().Locator("[aria-current=\"true\"]")).ToContainTextAsync("Allocate Step E2E");
        await Expect(Page.GetByRole(AriaRole.Group, new() { Name = "Total EUR", Exact = true })).ToContainTextAsync("6,400.00");
        await Expect(Page.GetByRole(AriaRole.Group, new() { Name = "Unallocated", Exact = true })).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task CreateLedger_WhenCurrencyTotalIsZero_ShouldSkipIt()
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
        await Expect(FundAmount("USD: Main budget / Food")).ToHaveValueAsync("");
        await Expect(usd.Locator(".plan-totals")).ToContainTextAsync(new Regex(@"Left\s*100\.00\s?USD"));

        // Act
        await CreateLedger.ClickAsync();

        // Assert
        await Expect(Page.GetByRole(AriaRole.Alert)).ToHaveTextAsync(new Regex(@"^Allocate all of USD: 100\.00\s?USD left\.$"));
        await RestInto("USD: Main budget / Food").ClickAsync();
        await Expect(FundAmount("USD: Main budget / Food")).ToHaveValueAsync("100");
        await CreateLedger.ClickAsync();
        await Page.WaitForURLAsync("**/dashboard");
        await Expect(Page.GetByRole(AriaRole.Group, new() { Name = "Total USD", Exact = true })).ToContainTextAsync("100.00");
    }

    private ILocator FundAmount(string label) => Page.GetByLabel(label, new() { Exact = true });

    private ILocator RestInto(string fund) => Page.GetByRole(AriaRole.Button, new() { Name = $"+ remainder into {fund}", Exact = true });

    private async Task ToAllocateStepAsync(string name, Func<Task>? accounts = null)
    {
        await Page.GotoAsync("/new-ledger");
        await Page.GetByLabel("Name", new() { Exact = true }).FillAsync(name);
        await Continue.ClickAsync();
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Set up your budgets" })).ToBeVisibleAsync();
        await Continue.ClickAsync();
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Add your accounts" })).ToBeVisibleAsync();
        accounts ??= Page.FillDefaultBalancesAsync;
        await accounts();
        await Continue.ClickAsync();
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Allocate your balances" })).ToBeVisibleAsync();
    }
}
