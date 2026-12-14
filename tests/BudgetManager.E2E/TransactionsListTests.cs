using System.Text.RegularExpressions;
using Shouldly;

namespace BudgetManager.E2E;

public class TransactionsListTests(TransactionsListTests.TransactionsListFixture fixture) : IClassFixture<TransactionsListTests.TransactionsListFixture>
{
    private const int Bulk = 60;

    public class TransactionsListFixture : PageFixture
    {
        protected override async Task SetUpAsync(IPage page)
        {
            await page.RegisterAndCreateLedgerAsync();
            var ledger = await page.GetLedgerAsync();
            var main = ledger.AccountId("Main Account");
            var cash = ledger.AccountId("Cash");
            var templates = await page.ApiAsync<List<Item>>("GET", $"/api/ledgers/{await page.LedgerIdAsync()}/allocationTemplates");

            for (var i = 1; i <= Bulk; i++)
            {
                await AddTransactionAsync(page, main, -1, $"Bulk {i:00} E2E", 20);
            }

            await AddTransactionAsync(page, main, -45, "Rent List E2E", 3);
            await page.ApiAsync("POST", $"/api/accounts/{main}/transfer", new
            {
                accountId = main,
                targetAccountId = cash,
                value = new { amount = 75, currency = "EUR" },
                date = TestData.Midnight(2),
                title = "Move List E2E",
            });
            await page.ApiAsync("POST", $"/api/accounts/{main}/transaction", new
            {
                accountId = main,
                value = new { amount = 3000, currency = "EUR" },
                date = TestData.Midnight(),
                title = "Salary List E2E",
                allocation = new { templateId = templates[0].Id },
            });
            await AddTransactionAsync(page, main, -20, "Groceries List E2E", 0);
        }

        private static Task AddTransactionAsync(IPage page, Guid accountId, decimal amount, string title, int daysAgo) =>
            page.ApiAsync("POST", $"/api/accounts/{accountId}/transaction", new
            {
                accountId,
                value = new { amount, currency = "EUR" },
                date = TestData.Midnight(daysAgo),
                title,
            });
    }

    private IPage Page => fixture.Page;
    private ILocator Transactions => Page.Locator("section[aria-labelledby=\"h-transactions\"]");
    private ILocator Dialog => Page.GetByRole(AriaRole.Dialog);

    [Fact]
    public async Task Feed_WhenOpened_ShouldShowDayHeadersWithNet_And_RowPerTransaction()
    {
        // Act
        await Page.GotoAsync("/dashboard");

        // Assert
        var today = Transactions.GetByRole(AriaRole.Row).Filter(new() { Has = Page.GetByRole(AriaRole.Rowheader, new() { Name = DayHeader(0), Exact = true }) });
        await Expect(today).ToBeVisibleAsync();
        await Expect(today).ToContainTextAsync(new Regex(@"\+2,980\.00\s?EUR"));
        await Expect(Transactions.GetByRole(AriaRole.Rowheader, new() { Name = DayHeader(3), Exact = true })).ToBeVisibleAsync();

        var rent = RowOf("Rent List E2E");
        await Expect(rent.Locator(".sym")).ToContainTextAsync("−");
        await Expect(AmountOf("Rent List E2E")).ToHaveTextAsync(new Regex(@"^45\.00\s?EUR$"));
        await Expect(rent.Locator(".meta")).ToHaveTextAsync("Main Account");
        await Expect(Transactions.GetByText(new Regex("[€$£]|zł"))).ToHaveCountAsync(0);

        var salary = RowOf("Salary List E2E");
        await Expect(salary.Locator(".sym")).ToContainTextAsync("+");
        await Expect(salary.Locator(".meta")).ToContainTextAsync("Main budget · Main Account");
        var move = RowOf("Move List E2E");
        await Expect(move.Locator(".sym")).ToContainTextAsync("→");
        await Expect(move.Locator(".meta")).ToHaveTextAsync("Main Account → Cash");
    }

    [Fact]
    public async Task Allocations_WhenToggled_ShouldExpandAndCollapse()
    {
        // Arrange
        await Page.GotoAsync("/dashboard");
        var toggle = RowOf("Salary List E2E").Locator("button.toggle");
        await Expect(toggle).ToHaveAccessibleNameAsync("Show allocations");
        await Expect(toggle).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(AllocationRows("Salary List E2E")).ToHaveCountAsync(0);

        // Act
        await toggle.ClickAsync();

        // Assert
        await Expect(toggle).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(toggle).ToHaveAccessibleNameAsync("Hide allocations");
        await Expect(AllocationRows("Salary List E2E")).ToHaveCountAsync(5);
        var food = Transactions.GetByRole(AriaRole.Row, new() { Name = "Food from income: Salary List E2E" });
        await Expect(food).ToContainTextAsync("600.00");
        await Expect(food.Locator(".sym")).ToContainTextAsync("↓");

        await toggle.ClickAsync();
        await Expect(AllocationRows("Salary List E2E")).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task Edit_WhenOpenedFromRowOrActions_ShouldSaveNewAmount()
    {
        // Arrange
        await Page.GotoAsync("/dashboard");
        await EditButton("Rent List E2E").ClickAsync();
        await Expect(Dialog.GetByLabel("Amount", new() { Exact = true })).ToHaveValueAsync("45");
        await Dialog.GetByRole(AriaRole.Button, new() { Name = "Cancel" }).ClickAsync();
        await Expect(Dialog).ToBeHiddenAsync();
        await PickAsync("Rent List E2E", "Edit");

        // Act
        await Dialog.GetByLabel("Amount", new() { Exact = true }).FillAsync("50");
        await Dialog.GetByRole(AriaRole.Button, new() { Name = "Save changes" }).ClickAsync();

        // Assert
        await Expect(Dialog).ToBeHiddenAsync();
        await Expect(AmountOf("Rent List E2E")).ToHaveTextAsync(new Regex(@"^50\.00\s?EUR$"));
    }

    [Fact]
    public async Task EditTransfer_WhenAmountChanges_ShouldSaveInItsOwnDialog()
    {
        // Arrange
        await Page.GotoAsync("/dashboard");
        await PickAsync("Move List E2E", "Edit");
        var edit = Page.GetByRole(AriaRole.Dialog, new() { Name = "Edit transfer" });
        await Expect(edit.GetByLabel("Amount", new() { Exact = true })).ToHaveValueAsync("75");
        await Expect(edit.GetByLabel("Title", new() { Exact = true })).ToHaveValueAsync("Move List E2E");

        // Act
        await edit.GetByLabel("Amount", new() { Exact = true }).FillAsync("80");
        await edit.GetByRole(AriaRole.Button, new() { Name = "Save changes" }).ClickAsync();

        // Assert
        await Expect(edit).ToBeHiddenAsync();
        await Expect(AmountOf("Move List E2E")).ToHaveTextAsync(new Regex(@"^80\.00\s?EUR$"));
    }

    [Fact]
    public async Task Copy_WhenExpenseOrTransfer_ShouldSaveCopyDatedToday()
    {
        // Arrange
        await Page.GotoAsync("/dashboard");
        await PickAsync("Groceries List E2E", "Copy");
        await Expect(Dialog.GetByLabel("Title", new() { Exact = true })).ToHaveValueAsync("Groceries List E2E");
        await Expect(Dialog.GetByLabel("Amount", new() { Exact = true })).ToHaveValueAsync("20");
        await Expect(Dialog.GetByLabel("Date", new() { Exact = true })).ToHaveValueAsync(TestData.Day());

        // Act
        await Dialog.GetByRole(AriaRole.Button, new() { Name = "Save transaction" }).ClickAsync();

        // Assert
        await Expect(Dialog).ToBeHiddenAsync();
        await Expect(EditButton("Groceries List E2E")).ToHaveCountAsync(2);

        await PickAsync("Move List E2E", "Copy");
        var copy = Page.GetByRole(AriaRole.Dialog, new() { Name = "New transfer" });
        await Expect(copy.GetByLabel("Amount", new() { Exact = true })).ToHaveValueAsync("80");
        await Expect(copy.GetByLabel("Date", new() { Exact = true })).ToHaveValueAsync(TestData.Day());
        await copy.GetByRole(AriaRole.Button, new() { Name = "Transfer", Exact = true }).ClickAsync();
        await Expect(copy).ToBeHiddenAsync();
        await Expect(EditButton("Move List E2E")).ToHaveCountAsync(2);
    }

    [Fact]
    public async Task Delete_WhenConfirmed_ShouldRemoveTransaction()
    {
        // Arrange
        await Page.GotoAsync("/dashboard");
        await PickAsync("Rent List E2E", "Delete");
        var confirm = Page.GetByRole(AriaRole.Dialog, new() { Name = "Delete transaction?" });
        await Expect(confirm).ToContainTextAsync("Rent List E2E");
        await Expect(confirm).ToContainTextAsync(new Regex(@"50\.00\s?EUR"));
        await confirm.GetByRole(AriaRole.Button, new() { Name = "Cancel" }).ClickAsync();
        await Expect(confirm).ToBeHiddenAsync();
        await Expect(EditButton("Rent List E2E")).ToBeVisibleAsync();
        await PickAsync("Rent List E2E", "Delete");

        // Act
        await confirm.GetByRole(AriaRole.Button, new() { Name = "Delete", Exact = true }).ClickAsync();

        // Assert
        await Expect(confirm).ToBeHiddenAsync();
        await Expect(EditButton("Rent List E2E")).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task Actions_WhenIncomeIsFullyAllocated_ShouldNotOfferAllocate()
    {
        // Act
        await Page.GotoAsync("/dashboard");

        // Assert
        var row = RowOf("Salary List E2E");
        await Expect(row.GetByRole(AriaRole.Button, new() { Name = "Edit", Exact = true })).ToBeVisibleAsync();
        await Expect(row.GetByRole(AriaRole.Button, new() { Name = "Copy", Exact = true })).ToBeVisibleAsync();
        await Expect(row.GetByRole(AriaRole.Button, new() { Name = "Delete", Exact = true })).ToBeVisibleAsync();
        await Expect(row.GetByRole(AriaRole.Button, new() { Name = "Allocate", Exact = true })).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task Scroll_WhenFeedHasMoreThanOnePage_ShouldLoadMore_And_EndWithOpeningBalances()
    {
        // Arrange
        await Page.GotoAsync("/dashboard");
        var count = Transactions.Locator(".foot .count");
        await Expect(count).ToHaveTextAsync(new Regex(@"^\d+ transactions$"));
        int.Parse((await count.TextContentAsync())!.Trim().Split(' ')[0]).ShouldBeGreaterThan(Bulk);
        var bulk = Transactions.GetByRole(AriaRole.Button, new() { NameRegex = new Regex(@"^Edit transaction: Bulk \d+ E2E$") });
        (await bulk.CountAsync()).ShouldBeLessThan(Bulk);
        var nextPage = Page.WaitForRequestAsync(r => r.Url.Contains("/feed") && r.Url.Contains("offset=50"));
        var region = Transactions.GetByRole(AriaRole.Region, new() { Name = "Transactions table" });

        // Act
        await ScrollUntilVisibleAsync(region, Transactions.GetByRole(AriaRole.Rowheader, new() { Name = "Opening balances" }));

        // Assert
        await nextPage;
        await Expect(EditButton("Bulk 01 E2E")).ToBeVisibleAsync();
        await Expect(EditButton("Groceries List E2E")).ToHaveCountAsync(0);
        await region.EvaluateAsync("(el) => el.scrollTo({ top: el.scrollHeight })");
        await Expect(Transactions.GetByText("Initial balance", new() { Exact = true }).First).ToBeVisibleAsync();
        await Expect(Transactions.Locator(".sym").Filter(new() { HasText = "=" }).First).ToBeVisibleAsync();
        await Expect(Transactions.GetByText("Initial allocation", new() { Exact = true }).First).ToBeVisibleAsync();
    }

    private static string DayHeader(int daysAgo) => $"{TestData.Weekday(daysAgo)}, {TestData.Day(daysAgo)}";

    private ILocator EditButton(string title) =>
        Transactions.GetByRole(AriaRole.Button, new() { Name = $"Edit transaction: {title}", Exact = true });

    private ILocator RowOf(string title) =>
        Transactions.GetByRole(AriaRole.Row).Filter(new() { Has = Page.GetByRole(AriaRole.Button, new() { Name = $"Edit transaction: {title}", Exact = true }) });

    private ILocator AllocationRows(string income) => Transactions.GetByRole(AriaRole.Row, new() { Name = $"from income: {income}" });

    private ILocator AmountOf(string title) => RowOf(title).Locator(".amt .amount");

    private Task PickAsync(string title, string action) =>
        RowOf(title).GetByRole(AriaRole.Button, new() { Name = action, Exact = true }).ClickAsync();

    // Every scroll to the bottom loads the next page of the virtual list, so it is repeated until the target shows.
    private static async Task ScrollUntilVisibleAsync(ILocator region, ILocator target)
    {
        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (true)
        {
            await region.EvaluateAsync("(el) => el.scrollTo({ top: el.scrollHeight })");
            try
            {
                await Expect(target).ToBeVisibleAsync(new() { Timeout = 1_000 });
                return;
            }
            catch (PlaywrightException) when (DateTime.UtcNow < deadline)
            {
            }
        }
    }
}
