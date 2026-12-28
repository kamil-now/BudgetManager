using System.Text.RegularExpressions;
using Shouldly;

namespace BudgetManager.E2E;

public class PhoneLayoutTests(PhoneLayoutTests.PhoneBudgetFixture fixture) : IClassFixture<PhoneLayoutTests.PhoneBudgetFixture>
{
    public class PhoneBudgetFixture : PageFixture
    {
        protected override BrowserNewContextOptions Options => BrowserContexts.Phone();

        protected override async Task SetUpAsync(IPage page)
        {
            await page.RegisterUserAsync();
            await page.GetByRole(AriaRole.Button, new() { Name = "Continue" }).ClickAsync();
            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Set up your funds" })).ToBeVisibleAsync();
            await page.GetByRole(AriaRole.Button, new() { Name = "Continue" }).ClickAsync();
            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Add your accounts" })).ToBeVisibleAsync();
            await page.FillDefaultBalancesAsync();
            await page.GetByRole(AriaRole.Button, new() { Name = "Continue" }).ClickAsync();
            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Allocate your balances" })).ToBeVisibleAsync();
            await page.AllocateDefaultBalancesAsync();
            await page.GetByRole(AriaRole.Button, new() { Name = "Create budget" }).ClickAsync();
            await page.WaitForURLAsync("**/dashboard");

            var budgetId = await page.BudgetIdAsync();
            var budget = await page.GetBudgetAsync();
            var main = budget.AccountId("Main Account");
            var cash = budget.AccountId("Cash");
            var fundId = budget.Funds[0].Id;

            await page.ApiAsync("POST", $"/api/budgets/{budgetId}/allocationTemplates", new
            {
                budgetId,
                name = "Default",
                steps = new[] { new { fundId, sequence = 0, type = 2 } },
            });
            await page.AddIncomeAsync(main, 500, "Phone Income E2E", []);
            await page.AddExpenseAsync(main, fundId, 18.5m, "Phone Lunch E2E");
            await page.ApiAsync("POST", $"/api/accounts/{main}/transfer", new
            {
                accountId = main,
                targetAccountId = cash,
                value = new { amount = 40, currency = "EUR" },
                date = TestData.Midnight(1),
                title = "Phone Move E2E",
            });
        }
    }

    private IPage Page => fixture.Page;
    private ILocator Transactions => Page.Locator("section[aria-labelledby=\"h-transactions\"]");
    private ILocator MenuButton => Page.Locator(".menu-btn");
    private ILocator Dialog => Page.GetByRole(AriaRole.Dialog);

    [Fact]
    public async Task Topbar_WhenOnPhone_ShouldHaveNoHeading_And_ShowBudgetOnMenuButton()
    {
        // Act
        await Page.GotoAsync("/dashboard");

        // Assert
        await Expect(Page.Locator(".topbar").GetByRole(AriaRole.Heading)).ToHaveCountAsync(0);
        await Expect(MenuButton).ToContainTextAsync("Default Budget");
        await Page.ExpectNoHorizontalScrollAsync();
    }

    [Fact]
    public async Task BalanceCard_WhenOnPhone_ShouldBeOnPageWithUnallocated()
    {
        // Act
        await Page.GotoAsync("/dashboard");

        // Assert
        var card = Page.GetByRole(AriaRole.Main).GetByRole(AriaRole.Region, new() { Name = "Balance" });
        await Expect(card).ToBeVisibleAsync();
        await Expect(card).ToContainTextAsync("Default Budget");
        await Expect(card).ToContainTextAsync("Unallocated");
        await Expect(card).ToContainTextAsync("500.00");
        await Expect(card).Not.ToContainTextAsync("In funds");
        await Expect(Page.Locator(".topbar").GetByRole(AriaRole.Group, new() { Name = "Total EUR" })).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task Drawer_WhenBudgetIsPicked_ShouldListBalanceBeforeName_And_Close()
    {
        // Arrange
        await Page.GotoAsync("/dashboard");
        await MenuButton.ClickAsync();
        var sidebar = Page.Locator("aside.sidebar.open");
        await Expect(sidebar).ToBeVisibleAsync();
        var budgets = sidebar.GetByRole(AriaRole.Navigation, new() { Name = "Budgets" }).Locator("button.budget");
        await Expect(budgets).ToHaveCountAsync(1);
        var money = await budgets.First.Locator(".budget-money").BoundingBoxAsync();
        var name = await budgets.First.Locator(".budget-name").BoundingBoxAsync();
        money.ShouldNotBeNull();
        name.ShouldNotBeNull();
        money.Y.ShouldBeLessThan(name.Y);
        await Expect(budgets.First.Locator(".budget-money")).ToContainTextAsync("EUR");
        await Page.ExpectNoHorizontalScrollAsync();

        // Act
        await budgets.First.ClickAsync();

        // Assert
        await Expect(Page.Locator("aside.sidebar.open")).ToHaveCountAsync(0);
        await Expect(Page).ToHaveURLAsync(new Regex("/dashboard"));
    }

    [Fact]
    public async Task TransactionRow_WhenOnPhone_ShouldBe44pxWithSymbolAmountTitleAndDetails()
    {
        // Arrange
        await Page.GotoAsync("/dashboard");

        // Act
        await ShowTabAsync("Transactions");

        // Assert
        var row = Transactions.GetByRole(AriaRole.Row)
            .Filter(new() { Has = Page.GetByRole(AriaRole.Button, new() { Name = "Edit transaction: Phone Lunch E2E", Exact = true }) });
        await Expect(row).ToBeVisibleAsync();
        var box = await row.BoundingBoxAsync();
        box.ShouldNotBeNull();
        Math.Round(box.Height).ShouldBe(44);
        var sym = await row.Locator(".sym").BoundingBoxAsync();
        var amt = await row.Locator(".amt").BoundingBoxAsync();
        var title = await row.Locator(".title-cell").BoundingBoxAsync();
        sym.ShouldNotBeNull();
        amt.ShouldNotBeNull();
        title.ShouldNotBeNull();
        sym.X.ShouldBeLessThan(amt.X);
        amt.X.ShouldBeLessThan(title.X);
        await Expect(row.Locator(".amt .amount")).ToHaveTextAsync(new Regex(@"^\d[\d,]*\.\d{2}\s?EUR$"));
        await Expect(row.Locator(".sym")).ToContainTextAsync("−");
        await Expect(row.Locator(".meta")).ToHaveTextAsync("Rent · Main Account");
        await Page.ExpectNoHorizontalScrollAsync();
    }

    [Fact]
    public async Task Filters_WhenOnPhone_ShouldBeHidden()
    {
        // Arrange
        await Page.GotoAsync("/dashboard");

        // Act
        await ShowTabAsync("Transactions");

        // Assert
        await Expect(Transactions.GetByRole(AriaRole.Button, new() { Name = "Filters" })).ToBeVisibleAsync();
        await Expect(Transactions.Locator("#tx-type")).ToBeHiddenAsync();
    }

    [Fact]
    public async Task Filters_WhenToggledOnPhone_ShouldBeVisible_And_TypeFilterShouldBeSelect()
    {
        // Arrange
        await Page.GotoAsync("/dashboard");
        await ShowTabAsync("Transactions");

        // Act
        await Transactions.GetByRole(AriaRole.Button, new() { Name = "Filters" }).ClickAsync();

        // Assert
        await Expect(Transactions.Locator("#tx-type")).ToBeVisibleAsync();
        await Expect(Transactions.GetByRole(AriaRole.Group, new() { Name = "Transaction type" })).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task RowActions_WhenOnPhone_ShouldOfferEditCopyDelete()
    {
        // Arrange
        await Page.GotoAsync("/dashboard");
        await ShowTabAsync("Transactions");

        // Act
        await Transactions.GetByRole(AriaRole.Button, new() { Name = "Actions for Phone Lunch E2E", Exact = true }).ClickAsync();

        // Assert
        await Expect(Page.GetByRole(AriaRole.Menuitem, new() { Name = "Edit", Exact = true })).ToBeVisibleAsync();
        await Expect(Page.GetByRole(AriaRole.Menuitem, new() { Name = "Copy", Exact = true })).ToBeVisibleAsync();
        await Expect(Page.GetByRole(AriaRole.Menuitem, new() { Name = "Delete", Exact = true })).ToBeVisibleAsync();
        await Page.Keyboard.PressAsync("Escape");
    }

    [Fact]
    public async Task TransactionsTable_WhenOnPhone_ShouldRenderOnlyWindowOfRows()
    {
        // Arrange
        await Page.GotoAsync("/dashboard");

        // Act
        await ShowTabAsync("Transactions");

        // Assert
        var region = Transactions.GetByRole(AriaRole.Region, new() { Name = "Transactions table" });
        await Expect(region).ToBeVisibleAsync();
        var box = await region.BoundingBoxAsync();
        box.ShouldNotBeNull();
        box.Height.ShouldBeGreaterThan(200);
        box.Height.ShouldBeLessThan(852);
    }

    [Theory]
    [InlineData("Income")]
    [InlineData("Expense")]
    [InlineData("Transfer")]
    [InlineData("Exchange")]
    [InlineData("Allocation")]
    [InlineData("Account")]
    [InlineData("Fund")]
    public async Task NewMenuDialog_WhenOnPhone_ShouldNotScrollSideways(string item)
    {
        // Arrange
        await Page.GotoAsync("/dashboard");

        // Act
        await Page.OpenNewAsync(item);

        // Assert
        await Expect(Dialog).ToBeVisibleAsync();
        await Page.ExpectNoHorizontalScrollAsync();
        await Page.ExpectNothingPastTheEdgeAsync(Dialog);
        await Dialog.GetByRole(AriaRole.Button, new() { Name = "Cancel", Exact = true }).ClickAsync();
        await Expect(Dialog).ToBeHiddenAsync();
    }

    [Fact]
    public async Task IncomeDialog_WhenCustomAllocationOnPhone_ShouldStayWithinScreen()
    {
        // Arrange
        await Page.GotoAsync("/dashboard");
        await Page.OpenNewAsync("Income");
        await Dialog.GetByLabel("Amount", new() { Exact = true }).FillAsync("1000");

        // Act
        await Dialog.GetByRole(AriaRole.Group, new() { Name = "Allocation", Exact = true }).GetByRole(AriaRole.Button, new() { Name = "Split by funds", Exact = true }).ClickAsync();
        await Dialog.AddStepAsync(1);

        // Assert
        await Page.ExpectNoHorizontalScrollAsync();
        await Page.ExpectNothingPastTheEdgeAsync(Dialog);
        await Dialog.GetByRole(AriaRole.Button, new() { Name = "Cancel", Exact = true }).ClickAsync();
    }

    [Fact]
    public async Task AllocationTemplatesDialog_WhenOnPhone_ShouldStayWithinScreen()
    {
        // Arrange
        await Page.GotoAsync("/dashboard");
        await ShowTabAsync("Funds");

        // Act
        await Page.Locator("section[aria-labelledby=\"h-funds\"]")
            .GetByRole(AriaRole.Button, new() { Name = "Allocation templates", Exact = true })
            .ClickAsync();

        // Assert
        await Expect(Dialog.GetByRole(AriaRole.List, new() { Name = "Templates" }).GetByRole(AriaRole.Listitem).First).ToBeVisibleAsync();
        await Page.ExpectNoHorizontalScrollAsync();
        await Page.ExpectNothingPastTheEdgeAsync(Dialog);
        await Dialog.GetByRole(AriaRole.Button, new() { Name = "Cancel", Exact = true }).ClickAsync();
    }

    [Fact]
    public async Task Statistics_WhenOnPhone_ShouldNotScrollSideways()
    {
        // Act
        await Page.GotoAsync("/statistics");

        // Assert
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Fund balances" })).ToBeVisibleAsync();
        await Page.ExpectNoHorizontalScrollAsync();
    }

    [Fact]
    public async Task Settings_WhenOnPhone_ShouldNotScrollSideways_NorDeleteAccountDialog()
    {
        // Arrange
        await Page.GotoAsync("/settings");
        await Expect(Page.GetByLabel("Date format", new() { Exact = true })).ToBeVisibleAsync();
        await Page.ExpectNoHorizontalScrollAsync();

        // Act
        await Page.GetByRole(AriaRole.Button, new() { Name = "Delete account…" }).ClickAsync();

        // Assert
        await Page.ExpectNoHorizontalScrollAsync();
        await Page.ExpectNothingPastTheEdgeAsync(Dialog);
        await Dialog.GetByRole(AriaRole.Button, new() { Name = "Cancel", Exact = true }).ClickAsync();
    }

    private Task ShowTabAsync(string name) =>
        Page.GetByRole(AriaRole.Group, new() { Name = "Dashboard" }).GetByRole(AriaRole.Button, new() { Name = name, Exact = true }).ClickAsync();
}
