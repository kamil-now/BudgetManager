using System.Text.RegularExpressions;
using Shouldly;

namespace BudgetManager.E2E;

public class IncomeAllocationTests(EmptyLedgerFixture fixture) : IClassFixture<EmptyLedgerFixture>
{
    private IPage Page => fixture.Page;
    private ILocator Budgets => Page.Locator("section[aria-labelledby=\"h-budgets\"]");
    private ILocator Transactions => Page.Locator("section[aria-labelledby=\"h-transactions\"]");
    private ILocator Dialog => Page.GetByRole(AriaRole.Dialog);
    private ILocator RemoveButtons => Dialog.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Remove line") });

    [Fact]
    public async Task SaveIncome_WhenSplitByTemplate_ShouldAllocateToFunds()
    {
        // Arrange
        await Page.GotoAsync("/dashboard");
        await StartIncomeAsync("3000", "Salary Template E2E");
        await Expect(Mode("Don't allocate")).ToHaveAttributeAsync("aria-pressed", "true");
        await UseTemplateAsync();
        await Expect(Takes(1)).ToContainTextAsync("3,000.00 EUR − 800.00 EUR = 2,200.00 EUR");
        await Expect(Takes(2)).ToContainTextAsync("2,200.00 EUR − 200.00 EUR = 2,000.00 EUR");
        await Expect(Takes(3)).ToContainTextAsync("2,000.00 EUR − 600.00 EUR = 1,400.00 EUR");
        await Expect(Takes(4)).ToContainTextAsync("1,400.00 EUR × 20% = 280.00 EUR");
        await Expect(Remainder(5)).ToHaveValueAsync("1,120.00 EUR");

        // Act
        await SaveAsync();

        // Assert
        await Expect(Fund("Food")).ToContainTextAsync("600.00");
        await Expect(Fund("Rent")).ToContainTextAsync("800.00");
        await Expect(Fund("Utilities")).ToContainTextAsync("200.00");
        await Expect(Fund("Entertainment")).ToContainTextAsync("280.00");
        await Expect(Fund("Savings")).ToContainTextAsync("1,120.00");
    }

    [Fact]
    public async Task SaveIncome_WhenCustomSteps_ShouldAllocateToFunds()
    {
        // Arrange
        await Page.GotoAsync("/dashboard");
        await StartIncomeAsync("500", "Bonus Custom E2E");
        await Mode("Split by funds").ClickAsync();
        await Dialog.AddStepAsync(1);
        await Dialog.GetByLabel("Fund 1", new() { Exact = true }).SelectOptionAsync(new SelectOptionValue { Label = "Food" });
        await Dialog.GetByLabel("Fund 1 amount", new() { Exact = true }).FillAsync("600");
        await Expect(Dialog.GetByText(new Regex(@"below the minimum of 600\.00\s?EUR"))).ToBeVisibleAsync();
        await Dialog.GetByLabel("Fund 1 amount", new() { Exact = true }).FillAsync("100");
        await Dialog.AddStepAsync(2);
        await Dialog.GetByLabel("Fund 2", new() { Exact = true }).SelectOptionAsync(new SelectOptionValue { Label = "Savings" });
        await LineType(2, "Percent").ClickAsync();
        await Dialog.GetByLabel("Fund 2 percent", new() { Exact = true }).FillAsync("50");
        await Dialog.GetByLabel("Fund 3", new() { Exact = true }).SelectOptionAsync(new SelectOptionValue { Label = "Rent" });
        await Expect(Takes(1)).ToContainTextAsync("100.00");
        await Expect(Takes(2)).ToContainTextAsync("200.00");
        await Expect(Remainder(3)).ToHaveValueAsync("200.00 EUR");

        // Act
        await SaveAsync();

        // Assert
        await Expect(Fund("Food")).ToContainTextAsync("700.00");
        await Expect(Fund("Savings")).ToContainTextAsync("1,320.00");
        await Expect(Fund("Rent")).ToContainTextAsync("1,000.00");
    }

    [Fact]
    public async Task EditIncome_WhenAllocated_ShouldPrefillSteps_And_DontAllocateShouldClearThem()
    {
        // Arrange
        await Page.GotoAsync("/dashboard");
        await Transactions.GetByRole(AriaRole.Button, new() { Name = "Edit transaction: Bonus Custom E2E" }).ClickAsync();
        await Expect(Dialog).ToBeVisibleAsync();
        await Expect(Mode("Split by funds")).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(RemoveButtons).ToHaveCountAsync(3);
        await Expect(LineType(1, "Fixed")).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(LineType(2, "Fixed")).ToHaveAttributeAsync("aria-pressed", "true");
        var values = Dialog.Locator("input[aria-label$=\" amount\"]");
        await Expect(values).ToHaveCountAsync(3);
        var amounts = await values.EvaluateAllAsync<string[]>("(els) => els.map((el) => el.value)");
        amounts.Order().ShouldBe(["100", "200", "200"]);

        // Act
        await Mode("Don't allocate").ClickAsync();
        await SaveAsync("Save changes");

        // Assert
        await Expect(Fund("Food")).ToContainTextAsync("600.00");
        await Expect(Fund("Savings")).ToContainTextAsync("1,120.00");
        await Expect(Fund("Rent")).ToContainTextAsync("800.00");
    }

    [Fact]
    public async Task SaveIncome_WhenFundRepeatsOnSteps_ShouldApplyStepsInOrder()
    {
        // Arrange
        await Page.GotoAsync("/dashboard");
        await StartIncomeAsync("1000", "Repeat Fund E2E");
        await Mode("Split by funds").ClickAsync();
        await Dialog.AddStepAsync(1);
        await Dialog.GetByLabel("Fund 1", new() { Exact = true }).SelectOptionAsync(new SelectOptionValue { Label = "Food" });
        await Dialog.GetByLabel("Fund 1 amount", new() { Exact = true }).FillAsync("100");
        await Dialog.AddStepAsync(2);
        await Dialog.GetByLabel("Fund 2", new() { Exact = true }).SelectOptionAsync(new SelectOptionValue { Label = "Food" });
        await LineType(2, "Percent").ClickAsync();
        await Dialog.GetByLabel("Fund 2 percent", new() { Exact = true }).FillAsync("10");
        await Dialog.GetByLabel("Fund 3", new() { Exact = true }).SelectOptionAsync(new SelectOptionValue { Label = "Savings" });
        await Expect(Takes(1)).ToContainTextAsync("100.00");
        await Expect(Takes(2)).ToContainTextAsync("90.00");
        await Expect(Remainder(3)).ToHaveValueAsync("810.00 EUR");

        // Act
        var rows = Dialog.GetByRole(AriaRole.List, new() { Name = "Steps", Exact = true }).GetByRole(AriaRole.Listitem);
        await rows.Nth(1).Locator(".drag-handle").DragToAsync(rows.Nth(0), new() { Steps = 10 });

        // Assert
        await Expect(LineType(1, "Percent")).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(Takes(1)).ToContainTextAsync("100.00");
        await Expect(Takes(2)).ToContainTextAsync("100.00");
        await Expect(Remainder(3)).ToHaveValueAsync("800.00 EUR");
        await SaveAsync();
        await Expect(Fund("Food")).ToContainTextAsync("800.00");
    }

    [Fact]
    public async Task SplitByFunds_WhenTemplateIsPicked_ShouldFillEditableSteps()
    {
        // Arrange
        await Page.GotoAsync("/dashboard");
        await StartIncomeAsync("2000", "Customize E2E");

        // Act
        await UseTemplateAsync();

        // Assert
        await Expect(Mode("Split by funds")).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(RemoveButtons).ToHaveCountAsync(4);
        await Expect(Dialog.GetByLabel("Fund 1 amount", new() { Exact = true })).ToHaveValueAsync("800");
        await Expect(Dialog.GetByLabel("Fund 4 percent", new() { Exact = true })).ToHaveValueAsync("20");
        await Expect(Remainder(5)).ToHaveValueAsync("320.00 EUR");
        await Dialog.GetByLabel("Fund 1 amount", new() { Exact = true }).FillAsync("900");
        await Expect(Remainder(5)).ToHaveValueAsync("240.00 EUR");
        await CancelAsync();
    }

    [Fact]
    public async Task SplitByFunds_WhenStepIsZero_ShouldAcceptIt()
    {
        // Arrange
        await Page.GotoAsync("/dashboard");
        await StartIncomeAsync("1000", "Zero Step E2E");
        await Mode("Split by funds").ClickAsync();
        await Dialog.AddStepAsync(1);
        await Dialog.GetByLabel("Fund 1", new() { Exact = true }).SelectOptionAsync(new SelectOptionValue { Label = "Food" });

        // Act
        await Dialog.GetByLabel("Fund 1 amount", new() { Exact = true }).FillAsync("0");

        // Assert
        await Expect(Dialog.GetByText(new Regex("greater than zero"))).ToHaveCountAsync(0);
        await Expect(Takes(1)).ToContainTextAsync("1,000.00 EUR − 0.00 EUR = 1,000.00 EUR");
        await CancelAsync();
    }

    [Fact]
    public async Task SplitByFunds_WhenAmountIsBelowTemplateMinimum_ShouldDisableTemplate()
    {
        // Arrange
        await Page.GotoAsync("/dashboard");
        await StartIncomeAsync("100", "Too Small E2E");

        // Act
        await Mode("Split by funds").ClickAsync();

        // Assert
        await Expect(Dialog.Locator("option", new() { HasTextRegex = new Regex("needs at least") })).ToBeDisabledAsync();
        await Dialog.GetByLabel("Amount", new() { Exact = true }).FillAsync("2000");
        await Expect(Dialog.GetByLabel("Template", new() { Exact = true })).Not.ToHaveValueAsync("");
        await Expect(Takes(1)).ToBeVisibleAsync();
        await CancelAsync();
    }

    [Fact]
    public async Task SaveExpense_WhenFundIsPicked_ShouldHideAllocation_And_PayFromFund()
    {
        // Arrange
        await Page.GotoAsync("/dashboard");
        await Page.OpenNewAsync("Income");
        var heading = Dialog.GetByRole(AriaRole.Heading, new() { Name = "Allocation", Exact = true });
        await Expect(heading).ToBeVisibleAsync();
        await Dialog.GetByRole(AriaRole.Button, new() { Name = "Expense", Exact = true }).ClickAsync();
        await Expect(heading).ToBeHiddenAsync();
        await CancelAsync();
        await Page.OpenNewAsync("Expense");
        await Expect(Dialog.GetByRole(AriaRole.Button, new() { Name = "Expense", Exact = true })).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(heading).ToBeHiddenAsync();
        await Dialog.GetByLabel("Account").SelectOptionAsync(new SelectOptionValue { Label = "Main Account" });
        await Dialog.GetByLabel("Amount", new() { Exact = true }).FillAsync("50");
        await Dialog.GetByLabel("Title", new() { Exact = true }).FillAsync("Groceries Fund E2E");
        await Expect(Dialog.GetByLabel("Fund", new() { Exact = true })).ToContainTextAsync("None");
        await Dialog.GetByLabel("Fund", new() { Exact = true }).SelectOptionAsync(new SelectOptionValue { Label = "Food" });

        // Act
        await SaveAsync();

        // Assert
        await Expect(Fund("Food")).ToContainTextAsync("750.00");
        var row = Transactions.GetByRole(AriaRole.Row)
            .Filter(new() { Has = Page.GetByRole(AriaRole.Button, new() { Name = "Edit transaction: Groceries Fund E2E" }) });
        await Expect(row.Locator(".meta")).ToContainTextAsync("Main budget / Food · Main Account");
    }

    private ILocator Fund(string name) =>
        Budgets.Locator("ul.tiles button.tile").Filter(new() { Has = Page.Locator(".tile-name", new() { HasTextRegex = new Regex($@"^\s*{name}\s*$") }) });

    private ILocator Mode(string name) =>
        Dialog.GetByRole(AriaRole.Group, new() { Name = "Allocation", Exact = true }).GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

    private ILocator LineType(int line, string type) =>
        Dialog.GetByRole(AriaRole.Group, new() { Name = $"Line {line} type" }).GetByRole(AriaRole.Button, new() { Name = type, Exact = true });

    private ILocator Takes(int line) => Dialog.Locator(".takes").Nth(line - 1);

    private ILocator Remainder(int line) => Dialog.GetByLabel($"Fund {line} remainder", new() { Exact = true });

    private async Task StartIncomeAsync(string amount, string title)
    {
        await Page.OpenNewAsync("Income");
        var account = Dialog.GetByLabel("Account");
        await Expect(account).Not.ToHaveValueAsync("");
        await account.SelectOptionAsync(new SelectOptionValue { Label = "Main Account" });
        await Dialog.GetByLabel("Amount", new() { Exact = true }).FillAsync(amount);
        await Dialog.GetByLabel("Title", new() { Exact = true }).FillAsync(title);
    }

    private async Task UseTemplateAsync()
    {
        await Mode("Split by funds").ClickAsync();
        await Expect(Dialog.GetByLabel("Template", new() { Exact = true })).Not.ToHaveValueAsync("");
    }

    private async Task SaveAsync(string label = "Save transaction")
    {
        await Dialog.GetByRole(AriaRole.Button, new() { Name = label }).ClickAsync();
        await Expect(Dialog).ToBeHiddenAsync();
    }

    private async Task CancelAsync()
    {
        await Dialog.GetByRole(AriaRole.Button, new() { Name = "Cancel" }).ClickAsync();
        await Expect(Dialog).ToBeHiddenAsync();
    }
}
