using System.Text.RegularExpressions;

namespace BudgetManager.E2E;

public class AllocateLaterTests(EmptyLedgerFixture fixture) : IClassFixture<EmptyLedgerFixture>
{
    private IPage Page => fixture.Page;
    private ILocator Budgets => Page.Locator("section[aria-labelledby=\"h-budgets\"]");
    private ILocator Transactions => Page.Locator("section[aria-labelledby=\"h-transactions\"]");
    private ILocator Dialog => Page.GetByRole(AriaRole.Dialog);
    private ILocator Total => Page.GetByRole(AriaRole.Group, new() { Name = "Total EUR", Exact = true });
    private ILocator Unallocated => Page.GetByRole(AriaRole.Group, new() { Name = "Unallocated", Exact = true });

    [Fact]
    public async Task Allocate_WhenFromNewMenu_ShouldAllocateEverythingUnallocatedWithTemplate()
    {
        // Arrange
        await Page.GotoAsync("/dashboard");
        await AddIncomeAsync("2000", "Unallocated Income E2E");
        await Expect(Unallocated).ToContainTextAsync("2,000.00");
        await Page.OpenNewAsync("Allocation");
        await Expect(Dialog.GetByRole(AriaRole.Heading, new() { Name = "Allocation", Exact = true })).ToBeVisibleAsync();
        await Expect(Dialog.Locator(".af-left")).ToContainTextAsync("2,000.00");
        await Expect(Dialog.GetByLabel("Amount", new() { Exact = true })).ToHaveValueAsync("2000");
        await Expect(Mode("Split by funds")).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(Takes(1)).ToContainTextAsync("2,000.00 EUR − 800.00 EUR = 1,200.00 EUR");
        await Expect(Takes(3)).ToContainTextAsync("1,000.00 EUR − 600.00 EUR = 400.00 EUR");
        await Expect(Takes(4)).ToContainTextAsync("400.00 EUR × 20% = 80.00 EUR");
        await Expect(Remainder(5)).ToHaveValueAsync("320.00 EUR");

        // Act
        await AllocateAsync();

        // Assert
        await Expect(Fund("Rent")).ToContainTextAsync("800.00");
        await Expect(Fund("Food")).ToContainTextAsync("600.00");
        await Expect(Fund("Savings")).ToContainTextAsync("320.00");
        await Expect(Unallocated).ToHaveCountAsync(0);
        await Expect(Total).Not.ToContainTextAsync("In funds");
    }

    [Fact]
    public async Task Allocate_WhenCustomSteps_ShouldAllocatePart()
    {
        // Arrange
        await Page.GotoAsync("/dashboard");
        await AddIncomeAsync("500", "Second Income E2E");
        await Page.OpenNewAsync("Allocation");
        await Expect(Dialog.Locator(".af-left")).ToContainTextAsync("500.00");
        await Dialog.GetByLabel("Amount", new() { Exact = true }).FillAsync("200");
        await Mode("Split by funds").ClickAsync();
        await Dialog.AddStepAsync(1);
        await Dialog.GetByLabel("Fund 1", new() { Exact = true }).SelectOptionAsync(new SelectOptionValue { Label = "Savings" });
        await Dialog.GetByRole(AriaRole.Group, new() { Name = "Line 1 type" }).GetByRole(AriaRole.Button, new() { Name = "Percent", Exact = true }).ClickAsync();
        await Dialog.GetByLabel("Fund 1 percent", new() { Exact = true }).FillAsync("50");
        await Dialog.GetByLabel("Fund 2", new() { Exact = true }).SelectOptionAsync(new SelectOptionValue { Label = "Savings" });
        await Expect(Dialog.Locator(".takes").First).ToContainTextAsync("100.00");
        await Dialog.GetByLabel("Title", new() { Exact = true }).FillAsync("Savings top-up E2E");

        // Act
        await AllocateAsync();

        // Assert
        await Expect(Fund("Savings")).ToContainTextAsync("520.00");
        await Expect(Unallocated).ToContainTextAsync("300.00");
    }

    [Fact]
    public async Task Allocate_WhenFromIncomeRow_ShouldAllocateThatIncome()
    {
        // Arrange
        await Page.GotoAsync("/dashboard");
        await AddIncomeAsync("300", "Row Income E2E");
        await Expect(Unallocated).ToContainTextAsync("600.00");
        await PickAsync("Row Income E2E", "Allocate");
        await Expect(Dialog.GetByRole(AriaRole.Heading, new() { Name = "Edit transaction" })).ToBeVisibleAsync();
        var allocation = Dialog.GetByRole(AriaRole.Group, new() { Name = "Allocation", Exact = true });
        await Expect(allocation.GetByRole(AriaRole.Button, new() { Name = "Don't allocate" })).Not.ToHaveAttributeAsync("aria-pressed", "true");
        await allocation.GetByRole(AriaRole.Button, new() { Name = "Split by funds", Exact = true }).ClickAsync();
        await Dialog.AddStepAsync(1);
        await Dialog.GetByLabel("Fund 1", new() { Exact = true }).SelectOptionAsync(new SelectOptionValue { Label = "Food" });
        await Dialog.GetByLabel("Fund 1 amount", new() { Exact = true }).FillAsync("300");

        // Act
        await Dialog.GetByRole(AriaRole.Button, new() { Name = "Save changes" }).ClickAsync();

        // Assert
        await Expect(Dialog).ToBeHiddenAsync();
        await Expect(Fund("Food")).ToContainTextAsync("900.00");
        await Expect(Unallocated).ToContainTextAsync("300.00");
    }

    [Fact]
    public async Task EditAllocation_WhenTitleChanges_ShouldShowNewTitleInFeed()
    {
        // Arrange
        await Page.GotoAsync("/dashboard");
        var row = Transactions.GetByRole(AriaRole.Row)
            .Filter(new() { Has = Page.GetByRole(AriaRole.Button, new() { Name = "Edit transaction: Savings top-up E2E" }) });
        await Expect(row.Locator(".sym")).ToContainTextAsync("↓");
        await Expect(row.Locator(".amt .amount")).ToHaveTextAsync(new Regex(@"^200\.00\s?EUR$"));
        await Expect(row.Locator(".meta")).ToHaveTextAsync("Main budget");
        await PickAsync("Savings top-up E2E", "Edit");
        await Expect(Dialog.GetByRole(AriaRole.Heading, new() { Name = "Edit allocation" })).ToBeVisibleAsync();
        await Expect(Dialog.GetByLabel("Title", new() { Exact = true })).ToHaveValueAsync("Savings top-up E2E");
        await Expect(LoadingAllocations).ToBeHiddenAsync();

        // Act
        await Dialog.GetByLabel("Title", new() { Exact = true }).FillAsync("Savings edited E2E");
        await Dialog.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();

        // Assert
        await Expect(Dialog).ToBeHiddenAsync();
        await Expect(EditButton("Savings edited E2E")).ToBeVisibleAsync();
        await Expect(EditButton("Savings top-up E2E")).ToHaveCountAsync(0);
        await Expect(Fund("Savings")).ToContainTextAsync("520.00");
    }

    [Fact]
    public async Task CopyAllocation_WhenSaved_ShouldBeDatedToday_And_DeleteShouldRemoveIt()
    {
        // Arrange
        await Page.GotoAsync("/dashboard");
        await PickAsync("Savings edited E2E", "Copy");
        await Expect(Dialog.GetByRole(AriaRole.Heading, new() { Name = "Allocation", Exact = true })).ToBeVisibleAsync();
        await Expect(Dialog.GetByLabel("Title", new() { Exact = true })).ToHaveValueAsync("Savings edited E2E");
        await Expect(LoadingAllocations).ToBeHiddenAsync();
        await Expect(Dialog.GetByLabel("Date", new() { Exact = true })).ToHaveValueAsync(TestData.Day());
        await Dialog.GetByLabel("Title", new() { Exact = true }).FillAsync("Savings copy E2E");

        // Act
        await AllocateAsync();

        // Assert
        await Expect(EditButton("Savings copy E2E")).ToBeVisibleAsync();
        await Expect(Fund("Savings")).ToContainTextAsync("720.00");

        await PickAsync("Savings copy E2E", "Delete");
        var confirm = Page.GetByRole(AriaRole.Dialog, new() { Name = "Delete transaction?" });
        await Expect(confirm).ToContainTextAsync("Savings copy E2E");
        await confirm.GetByRole(AriaRole.Button, new() { Name = "Delete", Exact = true }).ClickAsync();
        await Expect(confirm).ToBeHiddenAsync();
        await Expect(EditButton("Savings copy E2E")).ToHaveCountAsync(0);
        await Expect(Fund("Savings")).ToContainTextAsync("520.00");
    }

    [Fact]
    public async Task Allocate_WhenLineIsNegative_ShouldMoveMoneyBetweenFunds()
    {
        // Arrange
        await Page.GotoAsync("/dashboard");
        await Page.OpenNewAsync("Allocation");
        await Dialog.GetByLabel("Amount", new() { Exact = true }).FillAsync("0");
        await Mode("Split by funds").ClickAsync();
        for (var i = 0; i < 4; i++)
        {
            await Dialog.GetByRole(AriaRole.Button, new() { Name = "Remove line 1", Exact = true }).ClickAsync();
        }

        await Dialog.AddStepAsync(1);
        await Dialog.GetByLabel("Fund 1", new() { Exact = true }).SelectOptionAsync(new SelectOptionValue { Label = "Food" });
        await Dialog.GetByLabel("Fund 1 amount", new() { Exact = true }).FillAsync("-100");
        await Dialog.AddStepAsync(2);
        await Dialog.GetByLabel("Fund 2", new() { Exact = true }).SelectOptionAsync(new SelectOptionValue { Label = "Savings" });
        await Dialog.GetByLabel("Fund 2 amount", new() { Exact = true }).FillAsync("100");
        await Dialog.GetByLabel("Title", new() { Exact = true }).FillAsync("Food to savings E2E");

        // Act
        await AllocateAsync();

        // Assert
        await Expect(Fund("Food")).ToContainTextAsync("800.00");
        await Expect(Fund("Savings")).ToContainTextAsync("620.00");
        await Expect(Unallocated).ToContainTextAsync("300.00");
        await PickAsync("Food to savings E2E", "Edit");
        await Expect(Dialog.GetByLabel("Title", new() { Exact = true })).ToHaveValueAsync("Food to savings E2E");
        await Expect(Dialog.GetByLabel("Amount", new() { Exact = true })).ToHaveValueAsync("0");
    }

    private ILocator Fund(string name) =>
        Budgets.Locator("ul.tiles button.tile").Filter(new() { Has = Page.Locator(".tile-name", new() { HasTextRegex = new Regex($@"^\s*{name}\s*$") }) });

    private ILocator Mode(string name) =>
        Dialog.GetByRole(AriaRole.Group, new() { Name = "Split" }).GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

    private ILocator LoadingAllocations => Dialog.GetByText("Loading the fund allocations…");

    private ILocator Takes(int line) => Dialog.Locator(".takes").Nth(line - 1);

    private ILocator Remainder(int line) => Dialog.GetByLabel($"Fund {line} remainder", new() { Exact = true });

    private ILocator EditButton(string title) =>
        Transactions.GetByRole(AriaRole.Button, new() { Name = $"Edit transaction: {title}", Exact = true });

    private async Task PickAsync(string title, string action) =>
        await Transactions.GetByRole(AriaRole.Row)
            .Filter(new() { Has = Page.GetByRole(AriaRole.Button, new() { Name = $"Edit transaction: {title}", Exact = true }) })
            .GetByRole(AriaRole.Button, new() { Name = action, Exact = true })
            .ClickAsync();

    private async Task AddIncomeAsync(string amount, string title)
    {
        await Page.OpenNewAsync("Income");
        await Expect(Dialog.GetByLabel("Account")).Not.ToHaveValueAsync("");
        await Dialog.GetByLabel("Account").SelectOptionAsync(new SelectOptionValue { Label = "Main Account" });
        await Dialog.GetByLabel("Amount", new() { Exact = true }).FillAsync(amount);
        await Dialog.GetByLabel("Title", new() { Exact = true }).FillAsync(title);
        await Dialog.GetByRole(AriaRole.Button, new() { Name = "Save transaction" }).ClickAsync();
        await Expect(Dialog).ToBeHiddenAsync();
    }

    private async Task AllocateAsync()
    {
        await Dialog.GetByRole(AriaRole.Button, new() { Name = "Allocate", Exact = true }).ClickAsync();
        await Expect(Dialog).ToBeHiddenAsync();
    }
}
