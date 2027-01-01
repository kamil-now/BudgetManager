using System.Text.RegularExpressions;

namespace BudgetManager.E2E;

public class AllocationTemplatesTests(BudgetFixture fixture) : IClassFixture<BudgetFixture>
{
    private IPage Page => fixture.Page;
    private ILocator Dialog => Page.GetByRole(AriaRole.Dialog);
    private ILocator Templates => Dialog.GetByRole(AriaRole.List, new() { Name = "Templates" }).GetByRole(AriaRole.Listitem);
    private ILocator Example => Dialog.GetByLabel("Example income", new() { Exact = true });

    [Fact]
    public async Task List_WhenBudgetIsNew_ShouldShowDefaultTemplateWithItsMinimum()
    {
        // Act
        await OpenListAsync();

        // Assert
        await Expect(Templates).ToHaveCountAsync(1);
        await Expect(Row("Default")).ToContainTextAsync("Minimum 1,600.00");
        await CloseListAsync();
    }

    [Fact]
    public async Task Edit_WhenDefaultTemplateIsOpened_ShouldShowItsSteps()
    {
        // Arrange
        await OpenListAsync();

        // Act
        await EditAsync("Default");

        // Assert
        await Expect(Dialog.GetByLabel("Name", new() { Exact = true })).ToHaveValueAsync("Default");
        await Expect(Amount(1)).ToHaveValueAsync("800");
        await Expect(Amount(2)).ToHaveValueAsync("200");
        await Expect(Amount(3)).ToHaveValueAsync("600");
        await Expect(Percent(4)).ToHaveValueAsync("20");
        await Expect(Percent(5)).ToHaveCountAsync(0);
        await Expect(FundOf(5).Locator("option:checked")).ToHaveTextAsync("Savings");
        await Expect(Example).ToHaveValueAsync("3200");
        await CancelAsync();
        await Expect(Row("Default")).ToBeVisibleAsync();
        await CloseListAsync();
    }

    [Fact]
    public async Task Edit_WhenExampleIncomeChanges_ShouldPreviewSteps()
    {
        // Arrange
        await OpenListAsync();
        await EditAsync("Default");

        // Act
        await Example.FillAsync("3000");

        // Assert
        await Expect(Takes(1)).ToContainTextAsync("3,000.00 − 800.00 = 2,200.00");
        await Expect(Takes(4)).ToContainTextAsync("1,400.00 × 20% = 280.00");
        await Expect(Remainder(5)).ToHaveValueAsync("1,120.00");
        await Expect(Dialog.Locator(".takes")).ToHaveCountAsync(4);

        await Dialog.GetByRole(AriaRole.Button, new() { Name = "Remove line 2", Exact = true }).ClickAsync();
        await Expect(Dialog.GetByLabel("Fund 5 amount")).ToHaveCountAsync(0);
        await Expect(Takes(3)).ToContainTextAsync("1,600.00 × 20% = 320.00");
        await Expect(Remainder(4)).ToHaveValueAsync("1,280.00");
        await CancelAsync();
        await CloseListAsync();
    }

    [Fact]
    public async Task Save_WhenTemplateIsEdited_ShouldKeepChanges()
    {
        // Arrange
        await OpenListAsync();
        await EditAsync("Default");
        await Percent(4).FillAsync("50");
        await Example.FillAsync("3000");
        await Expect(Takes(4)).ToContainTextAsync("1,400.00 × 50% = 700.00");
        await Expect(Remainder(5)).ToHaveValueAsync("700.00");

        // Act
        await SaveAsync();

        // Assert
        await Expect(Row("Default")).ToBeVisibleAsync();
        await EditAsync("Default");
        await Expect(Percent(4)).ToHaveValueAsync("50");
        await Expect(Example).ToHaveValueAsync("3000");
        await CancelAsync();
        await CloseListAsync();
    }

    [Fact]
    public async Task Save_WhenPercentIsInvalid_ShouldRefuse()
    {
        // Arrange
        await OpenListAsync();
        await EditAsync("Default");
        await Percent(4).FillAsync("120");
        await Expect(Dialog.GetByText("A percent must be above 0 and at most 100.")).ToBeVisibleAsync();

        // Act
        await SaveAsync();

        // Assert
        await Expect(Dialog.GetByRole(AriaRole.Heading, new() { Name = "Edit Default", Exact = true })).ToBeVisibleAsync();
        await Expect(Dialog.GetByRole(AriaRole.Alert)).ToBeVisibleAsync();
        await CancelAsync();
        await CloseListAsync();
    }

    [Fact]
    public async Task Save_WhenStepsAreReordered_ShouldKeepNewOrder()
    {
        // Arrange
        await OpenListAsync();
        await EditAsync("Default");
        await Expect(FundOf(1).Locator("option:checked")).ToHaveTextAsync("Rent");
        var rows = Dialog.GetByRole(AriaRole.List, new() { Name = "Steps", Exact = true }).GetByRole(AriaRole.Listitem);
        await rows.Nth(1).Locator(".drag-handle").DragToAsync(rows.Nth(0), new() { Steps = 10 });
        await Expect(FundOf(1).Locator("option:checked")).ToHaveTextAsync("Utilities");

        // Act
        await SaveAsync();

        // Assert
        await Expect(Row("Default")).ToBeVisibleAsync();
        await EditAsync("Default");
        await Expect(FundOf(1).Locator("option:checked")).ToHaveTextAsync("Utilities");
        await Expect(FundOf(2).Locator("option:checked")).ToHaveTextAsync("Rent");
        await CancelAsync();
        await CloseListAsync();
    }

    [Fact]
    public async Task New_WhenOpened_ShouldHaveStepForEachFund()
    {
        // Arrange
        await OpenListAsync();

        // Act
        await NewAsync();

        // Assert
        await Expect(Dialog.GetByLabel(new Regex(@"^Fund \d+$")).Locator("option:checked"))
            .ToHaveTextAsync(["Rent", "Utilities", "Food", "Entertainment", "Savings"]);
        await CancelAsync();
        await CloseListAsync();
    }

    [Fact]
    public async Task Save_WhenNewTemplateIsNamed_ShouldAddSecondTemplate()
    {
        // Arrange
        await OpenListAsync();
        await NewAsync();
        await Dialog.GetByLabel("Name", new() { Exact = true }).FillAsync("Dollar plan");
        await Dialog.GetByRole(AriaRole.Button, new() { Name = "Clear", Exact = true }).ClickAsync();
        await Expect(FundOf(2)).ToHaveCountAsync(0);
        await Dialog.AddStepAsync(1);
        await FundOf(1).SelectOptionAsync(new SelectOptionValue { Label = "Food" });
        await Amount(1).FillAsync("100");
        await Dialog.AddStepAsync(2);
        await FundOf(2).SelectOptionAsync(new SelectOptionValue { Label = "Food" });
        await LineType(2, "Percent").ClickAsync();
        await Percent(2).FillAsync("10");
        await FundOf(3).SelectOptionAsync(new SelectOptionValue { Label = "Food" });
        await Example.FillAsync("300");
        await Expect(Takes(2)).ToContainTextAsync("200.00 × 10% = 20.00");
        await Expect(Remainder(3)).ToHaveValueAsync("180.00");

        // Act
        await SaveAsync();

        // Assert
        await Expect(Templates).ToHaveCountAsync(2);
        await EditAsync("Dollar plan");
        await Expect(Amount(1)).ToHaveValueAsync("100");
        await Expect(Percent(2)).ToHaveValueAsync("10");
        await Expect(Example).ToHaveValueAsync("300");
        await CancelAsync();
        await CloseListAsync();
    }

    [Fact]
    public async Task Remove_WhenConfirmed_ShouldRemoveTemplate()
    {
        // Arrange
        await OpenListAsync();
        await Dialog.GetByRole(AriaRole.Button, new() { Name = "Remove Dollar plan", Exact = true }).ClickAsync();
        await Dialog.GetByRole(AriaRole.Button, new() { Name = "Keep it", Exact = true }).ClickAsync();
        await Expect(Row("Dollar plan")).ToBeVisibleAsync();

        // Act
        await Dialog.GetByRole(AriaRole.Button, new() { Name = "Remove Dollar plan", Exact = true }).ClickAsync();
        await Dialog.GetByRole(AriaRole.Button, new() { Name = "Yes, remove", Exact = true }).ClickAsync();

        // Assert
        await Expect(Row("Dollar plan")).ToHaveCountAsync(0);
        await Expect(Templates).ToHaveCountAsync(1);
        await CloseListAsync();
        await OpenListAsync();
        await Expect(Templates).ToHaveCountAsync(1);
        await CloseListAsync();
    }

    private ILocator Row(string name) => Templates.Filter(new() { Has = Page.Locator(".tpl-name", new() { HasText = name }) });

    private ILocator FundOf(int line) => Dialog.GetByLabel($"Fund {line}", new() { Exact = true });

    private ILocator LineType(int line, string type) =>
        Dialog.GetByRole(AriaRole.Group, new() { Name = $"Line {line} type" }).GetByRole(AriaRole.Button, new() { Name = type, Exact = true });

    private ILocator Amount(int line) => Dialog.GetByLabel($"Fund {line} amount", new() { Exact = true });

    private ILocator Percent(int line) => Dialog.GetByLabel($"Fund {line} percent", new() { Exact = true });

    private ILocator Takes(int line) => Dialog.Locator(".takes").Nth(line - 1);

    private ILocator Remainder(int line) => Dialog.GetByLabel($"Fund {line} remainder", new() { Exact = true });

    private Task SaveAsync() => Dialog.GetByRole(AriaRole.Button, new() { Name = "Save template", Exact = true }).ClickAsync();

    private Task CancelAsync() => Dialog.GetByRole(AriaRole.Button, new() { Name = "Cancel", Exact = true }).ClickAsync();

    private Task NewAsync() => Dialog.GetByRole(AriaRole.Button, new() { Name = "New template", Exact = true }).ClickAsync();

    private async Task EditAsync(string name)
    {
        await Dialog.GetByRole(AriaRole.Button, new() { Name = $"Edit {name}", Exact = true }).ClickAsync();
        await Expect(Dialog.GetByRole(AriaRole.Heading, new() { Name = $"Edit {name}", Exact = true })).ToBeVisibleAsync();
    }

    private async Task OpenListAsync()
    {
        await Page.GotoAsync("/dashboard");
        await Page.Locator("section[aria-labelledby=\"h-funds\"]")
            .GetByRole(AriaRole.Button, new() { Name = "Allocation templates", Exact = true })
            .ClickAsync();
        await Expect(Dialog).ToBeVisibleAsync();
        await Expect(Row("Default")).ToBeVisibleAsync();
    }

    private async Task CloseListAsync()
    {
        await CancelAsync();
        await Expect(Dialog).ToBeHiddenAsync();
    }
}
