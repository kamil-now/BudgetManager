using System.Text.RegularExpressions;

namespace BudgetManager.E2E;

public class MenuTests(BudgetFixture fixture) : IClassFixture<BudgetFixture>
{
    private IPage Page => fixture.Page;
    private ILocator Budgets => Page.BudgetNav().Locator("button.budget");
    private ILocator Current => Page.BudgetNav().Locator("[aria-current=\"true\"]");
    private ILocator NewButton => Page.GetByRole(AriaRole.Button, new() { Name = "New", Exact = true });
    private ILocator Menu => Page.GetByRole(AriaRole.Menu);

    [Fact]
    public async Task Sidebar_WhenNewBudgetIsClicked_ShouldOpenWizard_And_CancelShouldReturn()
    {
        // Arrange
        await Page.GotoAsync("/dashboard");
        await Expect(Budgets).ToHaveCountAsync(1);
        await Expect(Current).ToContainTextAsync("Default Budget");
        await Expect(Current).ToContainTextAsync("6,400.00");
        await Expect(Current).ToContainTextAsync("EUR");

        // Act
        await Page.BudgetNav().GetByRole(AriaRole.Link, new() { Name = "New budget", Exact = true }).ClickAsync();

        // Assert
        await Page.WaitForURLAsync("**/new-budget");
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Create a new budget" })).ToBeVisibleAsync();
        await Expect(Page.GetByLabel("Name", new() { Exact = true })).ToHaveValueAsync("");
        await Page.GetByRole(AriaRole.Link, new() { Name = "Cancel", Exact = true }).ClickAsync();
        await Page.WaitForURLAsync("**/dashboard");
        await Expect(Current).ToContainTextAsync("Default Budget");
    }

    [Fact]
    public async Task Sidebar_WhenSecondBudgetExists_ShouldSwitchBetweenBoth()
    {
        // Arrange
        await Page.CreateBudgetAsync("Second Budget E2E");
        await Expect(Budgets).ToHaveCountAsync(2);
        await Expect(Current).ToContainTextAsync("Second Budget E2E");

        // Act
        await Page.BudgetNav().GetByRole(AriaRole.Button, new() { NameRegex = new Regex("Default Budget") }).ClickAsync();

        // Assert
        await Expect(Current).ToContainTextAsync("Default Budget");
        await Expect(Page.GetByRole(AriaRole.Group, new() { Name = "Total EUR", Exact = true })).ToContainTextAsync("6,400.00");
    }

    [Fact]
    public async Task NewMenu_WhenNavigatedWithKeyboard_ShouldMoveFocusAndOpenItems()
    {
        // Arrange
        await Page.GotoAsync("/dashboard");
        await Expect(NewButton).ToBeEnabledAsync();
        await NewButton.FocusAsync();

        // Act
        await Page.Keyboard.PressAsync("ArrowDown");

        // Assert
        await Expect(Menu).ToBeVisibleAsync();
        await Expect(NewButton).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(Item("Income")).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("ArrowDown");
        await Expect(Item("Expense")).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("End");
        await Expect(Item("Fund")).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("ArrowDown");
        await Expect(Item("Income")).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("ArrowUp");
        await Expect(Item("Fund")).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("Home");
        await Expect(Item("Income")).ToBeFocusedAsync();

        await Page.Keyboard.PressAsync("t");
        await Expect(Item("Transfer")).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("a");
        await Expect(Item("Allocation")).ToBeFocusedAsync();
        await Expect(Item("Allocation")).ToHaveAttributeAsync("aria-disabled", "true");

        await Page.Keyboard.PressAsync("Escape");
        await Expect(Menu).ToBeHiddenAsync();
        await Expect(NewButton).ToBeFocusedAsync();

        await Page.Keyboard.PressAsync("ArrowUp");
        await Expect(Item("Fund")).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("ArrowUp");
        await Expect(Item("Account")).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("Enter");
        var dialog = Page.GetByRole(AriaRole.Dialog, new() { Name = "Add account" });
        await Expect(dialog).ToBeVisibleAsync();
        await Expect(Menu).ToBeHiddenAsync();

        await dialog.GetByRole(AriaRole.Button, new() { Name = "Cancel", Exact = true }).ClickAsync();
        await Expect(dialog).ToBeHiddenAsync();
        await Expect(NewButton).ToBeFocusedAsync();
    }

    [Fact]
    public async Task BudgetMenu_WhenBudgetIsRenamed_ShouldShowNewNameInSidebar()
    {
        // Arrange
        await Page.GotoAsync("/dashboard");
        await Page.BudgetNav().GetByRole(AriaRole.Button, new() { Name = "Budget actions", Exact = true }).ClickAsync();
        await Item("Rename budget").ClickAsync();
        var dialog = Page.GetByRole(AriaRole.Dialog, new() { Name = "Rename budget" });
        await Expect(dialog.GetByLabel("Name", new() { Exact = true })).ToHaveValueAsync("Default Budget");
        await dialog.GetByLabel("Name", new() { Exact = true }).FillAsync("Renamed Budget E2E");

        // Act
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Save changes", Exact = true }).ClickAsync();

        // Assert
        await Expect(dialog).ToBeHiddenAsync();
        await Expect(Current).ToContainTextAsync("Renamed Budget E2E");
    }

    private ILocator Item(string name) => Page.GetByRole(AriaRole.Menuitem, new() { Name = name, Exact = true });
}
