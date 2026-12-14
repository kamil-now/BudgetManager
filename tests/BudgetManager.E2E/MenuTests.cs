using System.Text.RegularExpressions;

namespace BudgetManager.E2E;

public class MenuTests(LedgerFixture fixture) : IClassFixture<LedgerFixture>
{
    private IPage Page => fixture.Page;
    private ILocator Ledgers => Page.LedgerNav().GetByRole(AriaRole.Button);
    private ILocator Current => Page.LedgerNav().Locator("[aria-current=\"true\"]");
    private ILocator NewButton => Page.GetByRole(AriaRole.Button, new() { Name = "New", Exact = true });
    private ILocator Menu => Page.GetByRole(AriaRole.Menu);

    [Fact]
    public async Task Sidebar_WhenNewLedgerIsClicked_ShouldOpenWizard_And_CancelShouldReturn()
    {
        // Arrange
        await Page.GotoAsync("/dashboard");
        await Expect(Ledgers).ToHaveCountAsync(1);
        await Expect(Current).ToContainTextAsync("Default Ledger");
        await Expect(Current).ToContainTextAsync("6,400.00");
        await Expect(Current).ToContainTextAsync("EUR");

        // Act
        await Page.LedgerNav().GetByRole(AriaRole.Link, new() { Name = "New ledger", Exact = true }).ClickAsync();

        // Assert
        await Page.WaitForURLAsync("**/new-ledger");
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Create a new ledger" })).ToBeVisibleAsync();
        await Expect(Page.GetByLabel("Name", new() { Exact = true })).ToHaveValueAsync("");
        await Page.GetByRole(AriaRole.Link, new() { Name = "Cancel", Exact = true }).ClickAsync();
        await Page.WaitForURLAsync("**/dashboard");
        await Expect(Current).ToContainTextAsync("Default Ledger");
    }

    [Fact]
    public async Task Sidebar_WhenSecondLedgerExists_ShouldSwitchBetweenBoth()
    {
        // Arrange
        await Page.CreateLedgerAsync("Second Ledger E2E");
        await Expect(Ledgers).ToHaveCountAsync(2);
        await Expect(Current).ToContainTextAsync("Second Ledger E2E");

        // Act
        await Page.LedgerNav().GetByRole(AriaRole.Button, new() { NameRegex = new Regex("Default Ledger") }).ClickAsync();

        // Assert
        await Expect(Current).ToContainTextAsync("Default Ledger");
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
        await Expect(Item("Budget")).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("ArrowDown");
        await Expect(Item("Income")).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("ArrowUp");
        await Expect(Item("Budget")).ToBeFocusedAsync();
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
        await Expect(Item("Budget")).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("ArrowUp");
        await Expect(Item("Account")).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("Enter");
        var dialog = Page.GetByRole(AriaRole.Dialog, new() { Name = "Add account" });
        await Expect(dialog).ToBeVisibleAsync();
        await Expect(Menu).ToBeHiddenAsync();

        await Page.Keyboard.PressAsync("Escape");
        await Expect(dialog).ToBeHiddenAsync();
        await Expect(NewButton).ToBeFocusedAsync();
    }

    private ILocator Item(string name) => Page.GetByRole(AriaRole.Menuitem, new() { Name = name, Exact = true });
}
