using System.Text.RegularExpressions;

namespace BudgetManager.E2E;

public class DashboardTests(BudgetFixture fixture) : IClassFixture<BudgetFixture>
{
    private IPage Page => fixture.Page;
    private ILocator Accounts => Section("h-accounts");
    private ILocator Funds => Section("h-funds");
    private ILocator Transactions => Section("h-transactions");
    private ILocator TypeFilter => Transactions.GetByLabel("Transaction type");
    private ILocator Dialog => Page.GetByRole(AriaRole.Dialog);

    [Fact]
    public async Task Dashboard_WhenBudgetIsNew_ShouldShowTopbarTotals()
    {
        // Act
        await Page.GotoAsync("/dashboard");

        // Assert
        var eur = Total("EUR");
        await Expect(eur).ToContainTextAsync("6,400.00");
        await Expect(eur).ToContainTextAsync("EUR");
        await Expect(eur).Not.ToContainTextAsync("In funds");
        await Expect(eur).Not.ToContainTextAsync("Unallocated");
        await Expect(eur.GetByRole(AriaRole.Button)).ToHaveCountAsync(0);
        await Expect(Page.GetByRole(AriaRole.Main).GetByText(new Regex("[€$£]|zł"))).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task AddTransaction_WhenIncomeAndExpense_ShouldListThemAndUpdateTotals()
    {
        // Arrange
        await Page.GotoAsync("/dashboard");

        // Act
        await AddTransactionAsync("Main Account", "2000", "Salary E2E");
        await AddTransactionAsync("Main Account", "800", "Rent E2E", fund: "Rent");

        // Assert
        await Expect(Transactions.GetByText("Salary E2E")).ToBeVisibleAsync();
        await Expect(Transactions.GetByText("Rent E2E")).ToBeVisibleAsync();
        await Expect(Total("EUR")).ToContainTextAsync("7,600.00");
        await Expect(Page.GetByRole(AriaRole.Group, new() { Name = "Unallocated", Exact = true })).ToContainTextAsync("2,000.00");
    }

    [Fact]
    public async Task EditTransaction_WhenAmountChanges_ShouldShowNewAmount()
    {
        // Arrange
        await Page.GotoAsync("/dashboard");
        await Transactions.GetByRole(AriaRole.Button, new() { Name = "Edit transaction: Salary E2E" }).ClickAsync();
        await Expect(Dialog).ToBeVisibleAsync();
        await Expect(Dialog.GetByText("Loading the fund allocations…")).ToBeHiddenAsync();

        // Act
        await Dialog.GetByLabel("Amount", new() { Exact = true }).FillAsync("2500");
        await Dialog.GetByRole(AriaRole.Button, new() { Name = "Save changes" }).ClickAsync();

        // Assert
        await Expect(Dialog).ToBeHiddenAsync();
        var row = Transactions.GetByRole(AriaRole.Row)
            .Filter(new() { Has = Page.GetByRole(AriaRole.Button, new() { Name = "Edit transaction: Salary E2E" }) });
        await Expect(row.Locator(".amt .amount")).ToHaveTextAsync(new Regex(@"^2,500\.00\s?EUR$"));
        await Expect(row.Locator(".sym")).ToContainTextAsync("+");
    }

    [Fact]
    public async Task TypeFilter_WhenPicked_ShouldShowOnlyThatType()
    {
        // Arrange
        await Page.GotoAsync("/dashboard");
        await OpenFiltersAsync();

        // Act
        await TypeFilter.SelectOptionAsync(new SelectOptionValue { Label = "Expense" });

        // Assert
        await Expect(Transactions.GetByText("Rent E2E")).ToBeVisibleAsync();
        await Expect(Transactions.GetByText("Salary E2E")).ToBeHiddenAsync();

        await TypeFilter.SelectOptionAsync(new SelectOptionValue { Label = "Income" });
        await Expect(Transactions.GetByText("Salary E2E")).ToBeVisibleAsync();
        await Expect(Transactions.GetByText("Rent E2E")).ToBeHiddenAsync();

        await TypeFilter.SelectOptionAsync(new SelectOptionValue { Label = "All" });
        await Expect(Transactions.GetByText("Rent E2E")).ToBeVisibleAsync();
        await Expect(Transactions.GetByText("Salary E2E")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Search_WhenTyped_ShouldFilterOnServer_And_ClearShouldResetFilters()
    {
        // Arrange
        await Page.GotoAsync("/dashboard");
        var search = Transactions.GetByLabel("Search");

        // Act
        await search.FillAsync("rent e2e");

        // Assert
        await Expect(Transactions.GetByText("Rent E2E")).ToBeVisibleAsync();
        await Expect(Transactions.GetByText("Salary E2E")).ToBeHiddenAsync();
        await Expect(Transactions.Locator(".foot .count")).ToHaveTextAsync("1 transaction");

        await search.FillAsync("MAIN ACCOUNT");
        await Expect(Transactions.GetByText("Rent E2E")).ToBeVisibleAsync();
        await Expect(Transactions.GetByText("Salary E2E")).ToBeVisibleAsync();

        await search.FillAsync("no such transaction");
        await Expect(Transactions.GetByText("No transactions match these filters.")).ToBeVisibleAsync();

        await Transactions.GetByRole(AriaRole.Button, new() { Name = "Clear", Exact = true }).ClickAsync();
        await Expect(search).ToHaveValueAsync("");
        await Expect(Transactions.GetByText("Salary E2E")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Scope_WhenAccountOrFundIsPicked_ShouldScopeTransactions_And_SecondClickShouldClearIt()
    {
        // Arrange
        await Page.GotoAsync("/dashboard");
        await AddTransactionAsync("Cash", "4.50", "Coffee E2E", fund: "Food");
        var cash = Accounts.Locator("button.tile").Filter(new() { HasText = "Cash" });

        // Act
        await cash.ClickAsync();

        // Assert
        await Expect(cash).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(Transactions.GetByText("Coffee E2E")).ToBeVisibleAsync();
        await Expect(Transactions.GetByText("Salary E2E")).ToBeHiddenAsync();

        await cash.ClickAsync();
        await Expect(cash).ToHaveAttributeAsync("aria-pressed", "false");
        await Expect(Transactions.GetByText("Salary E2E")).ToBeVisibleAsync();

        var food = Funds.Locator("button.tile").Filter(new() { HasText = "Food" });
        await food.ClickAsync();
        await Expect(food).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(Transactions.GetByText("Coffee E2E")).ToBeVisibleAsync();
        await food.ClickAsync();
        await Expect(food).ToHaveAttributeAsync("aria-pressed", "false");
        await Expect(Transactions.GetByText("Salary E2E")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task ScopeChip_WhenCleared_ShouldShowAllTransactions()
    {
        // Arrange
        await Page.GotoAsync("/dashboard");
        var cash = Accounts.Locator("button.tile").Filter(new() { HasText = "Cash" });
        await cash.ClickAsync();
        await Expect(Transactions.GetByText("Salary E2E")).ToBeHiddenAsync();

        // Act
        await Transactions.GetByRole(AriaRole.Button, new() { Name = "Clear scope Account: Cash" }).ClickAsync();

        // Assert
        await Expect(cash).ToHaveAttributeAsync("aria-pressed", "false");
        await Expect(Transactions.GetByText("Account: Cash")).ToBeHiddenAsync();
        await Expect(Transactions.GetByText("Salary E2E")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Period_WhenPicked_ShouldFillDates_And_ShowOnlyTransactionsInThem()
    {
        // Arrange
        await Page.GotoAsync("/dashboard");
        await AddTransactionAsync("Main Account", "300", "Old Bonus E2E", date: TestData.Day(60));
        await OpenFiltersAsync();
        var period = Transactions.GetByLabel("Period");
        var from = Transactions.GetByLabel("From", new() { Exact = true });
        var to = Transactions.GetByLabel("To", new() { Exact = true });
        await Expect(period).ToHaveValueAsync("all");
        await Expect(Transactions.GetByText("Salary E2E")).ToBeVisibleAsync();
        await Expect(Transactions.GetByText("Old Bonus E2E")).ToBeVisibleAsync();

        // Act
        await period.SelectOptionAsync(new SelectOptionValue { Label = "Last 30 days" });

        // Assert
        await Expect(from).ToHaveValueAsync(TestData.Day(29));
        await Expect(to).ToHaveValueAsync(TestData.Day());
        await Expect(Transactions.GetByText("Salary E2E")).ToBeVisibleAsync();
        await Expect(Transactions.GetByText("Old Bonus E2E")).ToBeHiddenAsync();

        await period.SelectOptionAsync(new SelectOptionValue { Label = "Last 90 days" });
        await Expect(Transactions.GetByText("Old Bonus E2E")).ToBeVisibleAsync();

        await period.SelectOptionAsync(new SelectOptionValue { Label = "Last 7 days" });
        await Expect(Transactions.GetByText("Old Bonus E2E")).ToBeHiddenAsync();

        await period.SelectOptionAsync(new SelectOptionValue { Label = "All time" });
        await Expect(from).ToHaveValueAsync("");
        await Expect(to).ToHaveValueAsync("");
        await Expect(Transactions.GetByText("Old Bonus E2E")).ToBeVisibleAsync();
        await Expect(Transactions.GetByText("Salary E2E")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Dates_WhenEdited_ShouldShowOnlyTransactionsInRange_And_SetPeriodToCustom()
    {
        // Arrange
        await Page.GotoAsync("/dashboard");
        await OpenFiltersAsync();

        // Act
        await Transactions.GetByLabel("From", new() { Exact = true }).FillAsync(TestData.Day(61));
        await Transactions.GetByLabel("To", new() { Exact = true }).FillAsync(TestData.Day(59));

        // Assert
        await Expect(Transactions.GetByLabel("Period")).ToHaveValueAsync("custom");
        await Expect(Transactions.GetByText("Old Bonus E2E")).ToBeVisibleAsync();
        await Expect(Transactions.GetByText("Salary E2E")).ToBeHiddenAsync();
        await Transactions.GetByRole(AriaRole.Button, new() { Name = "Clear", Exact = true }).ClickAsync();
    }

    [Fact]
    public async Task Dates_WhenFromIsAfterTo_ShouldShowError()
    {
        // Arrange
        await Page.GotoAsync("/dashboard");
        await OpenFiltersAsync();

        // Act
        await Transactions.GetByLabel("From", new() { Exact = true }).FillAsync(TestData.Day(1));
        await Transactions.GetByLabel("To", new() { Exact = true }).FillAsync(TestData.Day(59));

        // Assert
        await Expect(Transactions.GetByRole(AriaRole.Alert)).ToHaveTextAsync("The start date must be on or before the end date.");
        await Transactions.GetByRole(AriaRole.Button, new() { Name = "Clear", Exact = true }).ClickAsync();
    }

    [Fact]
    public async Task AddAccount_WhenFromNewMenu_ShouldListIt()
    {
        // Arrange
        await Page.GotoAsync("/dashboard");
        await Page.OpenNewAsync("Account");
        await Dialog.GetByLabel("Name", new() { Exact = true }).FillAsync("Travel Fund");
        await Dialog.GetByLabel("Initial balance", new() { Exact = true }).FillAsync("300");

        // Act
        await Dialog.GetByRole(AriaRole.Button, new() { Name = "Add account" }).ClickAsync();

        // Assert
        await Expect(Dialog).ToBeHiddenAsync();
        await Expect(Accounts.GetByText("Travel Fund")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task AddAccount_WhenFromAccountsPanel_ShouldOpenDialog()
    {
        // Arrange
        await Page.GotoAsync("/dashboard");

        // Act
        await Accounts.GetByRole(AriaRole.Button, new() { Name = "Add account", Exact = true }).ClickAsync();

        // Assert
        var dialog = Page.GetByRole(AriaRole.Dialog, new() { Name = "Add account" });
        await Expect(dialog).ToBeVisibleAsync();
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Cancel", Exact = true }).ClickAsync();
        await Expect(dialog).ToBeHiddenAsync();
    }

    [Fact]
    public async Task CreateFund_WhenFromNewMenu_ShouldListIt()
    {
        // Arrange
        await Page.GotoAsync("/dashboard");
        await Page.OpenNewAsync("Fund");
        await Dialog.GetByLabel("Name", new() { Exact = true }).FillAsync("Flights E2E");

        // Act
        await Dialog.GetByRole(AriaRole.Button, new() { Name = "Create fund" }).ClickAsync();

        // Assert
        await Expect(Dialog).ToBeHiddenAsync();
        await Expect(Funds.GetByText("Flights E2E")).ToBeVisibleAsync();
        await Expect(Funds.GetByRole(AriaRole.Button, new() { Name = "Actions for Flights E2E" })).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Transfer_WhenBetweenTwoAccounts_ShouldListItUnderTransfers()
    {
        // Arrange
        await Page.GotoAsync("/dashboard");
        await Page.OpenNewAsync("Transfer");
        await Dialog.GetByLabel("From", new() { Exact = true }).SelectOptionAsync(new SelectOptionValue { Index = 0 });
        await Dialog.GetByLabel("To", new() { Exact = true }).SelectOptionAsync(new SelectOptionValue { Index = 1 });
        await Dialog.GetByLabel("Amount", new() { Exact = true }).FillAsync("50");
        await Dialog.GetByLabel("Title", new() { Exact = true }).FillAsync("Transfer E2E");

        // Act
        await Dialog.GetByRole(AriaRole.Button, new() { Name = "Transfer" }).ClickAsync();

        // Assert
        await Expect(Dialog).ToBeHiddenAsync();
        await Expect(Transactions.GetByText("Transfer E2E")).ToBeVisibleAsync();
        await OpenFiltersAsync();
        await TypeFilter.SelectOptionAsync(new SelectOptionValue { Label = "Transfers" });
        await Expect(Transactions.GetByText("Transfer E2E")).ToBeVisibleAsync();
        await Expect(Transactions.GetByText("Salary E2E")).ToBeHiddenAsync();
        await TypeFilter.SelectOptionAsync(new SelectOptionValue { Label = "All" });
    }

    [Fact]
    public async Task Exchange_WhenCurrenciesDiffer_ShouldListItUnderExchanges_And_AddTotal()
    {
        // Arrange
        await Page.GotoAsync("/dashboard");
        await Page.OpenNewAsync("Exchange");
        await Dialog.GetByLabel("Sell currency").SelectOptionAsync("EUR");
        await Dialog.GetByLabel("You sell").FillAsync("100");
        await Dialog.GetByLabel("Buy currency").SelectOptionAsync("USD");
        await Dialog.GetByLabel("You buy").FillAsync("110");
        await Dialog.GetByLabel("Title", new() { Exact = true }).FillAsync("Exchange E2E");

        // Act
        await Dialog.GetByRole(AriaRole.Button, new() { Name = "Save exchange" }).ClickAsync();

        // Assert
        await Expect(Dialog).ToBeHiddenAsync();
        await Expect(Transactions.GetByText("Exchange E2E")).ToBeVisibleAsync();
        await OpenFiltersAsync();
        await TypeFilter.SelectOptionAsync(new SelectOptionValue { Label = "Exchanges" });
        await Expect(Transactions.GetByText("Exchange E2E")).ToBeVisibleAsync();
        await Expect(Transactions.GetByText("Transfer E2E")).ToBeHiddenAsync();
        await Expect(Total("USD")).ToContainTextAsync("110.00");
        await Expect(Total("USD")).ToContainTextAsync("USD");
    }

    [Fact]
    public async Task Navigation_WhenLinksAreClicked_ShouldOpenMainSections()
    {
        // Arrange
        await Page.GotoAsync("/dashboard");
        var nav = Page.GetByRole(AriaRole.Navigation, new() { Name = "Main" });
        await Expect(nav.GetByRole(AriaRole.Link)).ToHaveCountAsync(2);

        // Act
        await nav.GetByRole(AriaRole.Link, new() { Name = "Settings", Exact = true }).ClickAsync();

        // Assert
        await Expect(Page).ToHaveURLAsync(new Regex("/settings"));
        await nav.GetByRole(AriaRole.Link, new() { Name = "Dashboard", Exact = true }).ClickAsync();
        await Expect(Page).ToHaveURLAsync(new Regex("/dashboard"));
    }

    [Theory]
    [InlineData("/transactions")]
    [InlineData("/budgets")]
    [InlineData("/statistics")]
    public async Task RetiredRoute_WhenOpened_ShouldRedirectToDashboard(string route)
    {
        // Act
        await Page.GotoAsync(route);

        // Assert
        await Expect(Page).ToHaveURLAsync(new Regex("/dashboard"));
    }

    private ILocator Section(string id) => Page.Locator($"section[aria-labelledby=\"{id}\"]");

    private ILocator Total(string currency) => Page.GetByRole(AriaRole.Group, new() { Name = $"Total {currency}", Exact = true });

    private async Task OpenFiltersAsync()
    {
        var toggle = Transactions.GetByRole(AriaRole.Button, new() { Name = "Filters" });
        if (await toggle.GetAttributeAsync("aria-expanded") == "false")
        {
            await toggle.ClickAsync();
        }
    }

    private async Task AddTransactionAsync(string account, string amount, string title, string? fund = null, string? date = null)
    {
        var kind = fund is null ? "Income" : "Expense";
        await Page.OpenNewAsync(kind);
        await Expect(Dialog.GetByLabel("Account")).Not.ToHaveValueAsync("");
        var type = Dialog.GetByRole(AriaRole.Group, new() { Name = "Transaction type" }).GetByRole(AriaRole.Button, new() { Name = kind, Exact = true });
        await Expect(type).ToHaveAttributeAsync("aria-pressed", "true");
        await Dialog.GetByLabel("Account").SelectOptionAsync(new SelectOptionValue { Label = account });
        await Dialog.GetByLabel("Amount", new() { Exact = true }).FillAsync(amount);
        if (fund is null)
        {
            await Dialog.GetByRole(AriaRole.Button, new() { Name = "Don't allocate", Exact = true }).ClickAsync();
        }
        else
        {
            await Dialog.GetByLabel("Fund", new() { Exact = true }).SelectOptionAsync(new SelectOptionValue { Label = fund });
        }

        if (date is not null)
        {
            await Dialog.GetByLabel("Date", new() { Exact = true }).FillAsync(date);
        }

        await Dialog.GetByLabel("Title", new() { Exact = true }).FillAsync(title);
        await Dialog.GetByRole(AriaRole.Button, new() { Name = "Save transaction" }).ClickAsync();
        await Expect(Dialog).ToBeHiddenAsync();
    }
}
