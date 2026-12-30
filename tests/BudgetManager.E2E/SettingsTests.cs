using System.Text.RegularExpressions;
using Shouldly;

namespace BudgetManager.E2E;

public class SettingsTests(SettingsTests.SettingsFixture fixture) : IClassFixture<SettingsTests.SettingsFixture>
{
    public class SettingsFixture : PageFixture
    {
        protected override async Task SetUpAsync(IPage page)
        {
            await page.RegisterAndCreateBudgetAsync();
            var budget = await page.GetBudgetAsync();
            await page.AddExpenseAsync(budget.AccountId("Main Account"), budget.FundId("Food"), 12, "Coffee Settings E2E");
        }
    }

    private IPage Page => fixture.Page;
    private ILocator Nav => Page.Locator("nav.nav");
    private ILocator Transactions => Page.Locator("section[aria-labelledby=\"h-transactions\"]");
    private ILocator Saved => Page.GetByRole(AriaRole.Status).Filter(new() { HasText = "Settings saved." });

    [Fact]
    public async Task Settings_WhenOpenedFromSidebar_ShouldShowPreferences()
    {
        // Arrange
        await Page.GotoAsync("/dashboard");

        // Act
        await Nav.GetByRole(AriaRole.Link, new() { Name = "Settings", Exact = true }).ClickAsync();

        // Assert
        await Expect(Page).ToHaveURLAsync(new Regex("/settings"));
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Level = 1, Name = "Settings" })).ToBeVisibleAsync();
        await Expect(Page.GetByLabel("Date format", new() { Exact = true })).ToHaveValueAsync("yyyy-MM-dd");
        await Expect(Page.GetByLabel("Language", new() { Exact = true })).ToHaveValueAsync("en");
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Delete account", Exact = true })).ToBeVisibleAsync();
    }

    [Fact]
    public async Task ExportData_WhenClicked_ShouldDownloadFile()
    {
        // Arrange
        await Page.GotoAsync("/settings");

        // Act
        var download = await Page.RunAndWaitForDownloadAsync(() => Page.GetByRole(AriaRole.Link, new() { Name = "Export data", Exact = true }).ClickAsync());

        // Assert
        download.SuggestedFilename.ShouldMatch(@"^budget-manager-export-\d{4}-\d{2}-\d{2}\.json$");
    }

    [Fact]
    public async Task DateFormat_WhenSaved_ShouldFormatDayHeaders_AlsoAfterReload()
    {
        // Arrange
        var (y, m, d) = (DateTime.Today.ToString("yyyy"), DateTime.Today.ToString("MM"), DateTime.Today.ToString("dd"));
        await Page.GotoAsync("/dashboard");
        await Transactions.GetByRole(AriaRole.Button, new() { Name = "Group days", Exact = true }).ClickAsync();
        await Expect(DayHeader($"{TestData.Weekday()}, {y}-{m}-{d}")).ToBeVisibleAsync();
        await Page.GotoAsync("/settings");
        await Page.GetByLabel("Date format", new() { Exact = true }).SelectOptionAsync("dd.MM.yyyy");

        // Act
        await SaveButton().ClickAsync();

        // Assert
        await Expect(Saved).ToBeVisibleAsync();
        await ReloadFromServerAsync();
        await Expect(Page.GetByLabel("Date format", new() { Exact = true })).ToHaveValueAsync("dd.MM.yyyy");
        await Page.GotoAsync("/dashboard");
        await Expect(DayHeader($"{TestData.Weekday()}, {d}.{m}.{y}")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task FavoriteCurrencies_WhenSaved_ShouldListThemFirstInCurrencyPicker()
    {
        // Arrange
        await Page.GotoAsync("/settings");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Remove USD", Exact = true }).ClickAsync();
        await Page.GetByLabel("Favorite to add", new() { Exact = true }).SelectOptionAsync("GBP");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Add favorite", Exact = true }).ClickAsync();

        // Act
        await SaveButton().ClickAsync();

        // Assert
        await Expect(Saved).ToBeVisibleAsync();
        await ReloadFromServerAsync();
        await Expect(Page.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Remove [A-Z]{3}$") })).ToHaveCountAsync(3);
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = "Remove GBP", Exact = true })).ToBeVisibleAsync();
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = "Remove USD", Exact = true })).ToHaveCountAsync(0);

        await Page.GotoAsync("/dashboard");
        await Page.OpenNewAsync("Expense");
        var dialog = Page.GetByRole(AriaRole.Dialog);
        var currency = dialog.GetByLabel("Currency", new() { Exact = true });
        await Expect(currency).ToHaveValueAsync("EUR");
        await Expect(currency.Locator("optgroup[label=\"Favorites\"] option")).ToHaveTextAsync(["EUR", "PLN", "GBP"]);
        await Expect(currency.Locator("optgroup[label=\"All currencies\"] option").First).Not.ToHaveTextAsync("EUR");
        await Expect(currency.Locator("optgroup[label=\"All currencies\"] option[value=\"USD\"]")).ToHaveCountAsync(1);
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Cancel", Exact = true }).ClickAsync();
        await Expect(dialog).ToBeHiddenAsync();
    }

    [Fact]
    public async Task Language_WhenPolishIsSaved_ShouldTranslateApp_AlsoAfterReload()
    {
        // Arrange
        await Page.GotoAsync("/settings");
        await Page.GetByLabel("Language", new() { Exact = true }).SelectOptionAsync("pl");

        // Act
        await SaveButton().ClickAsync();

        // Assert
        await Expect(Page.GetByRole(AriaRole.Status).Filter(new() { HasText = "Ustawienia zostały zapisane." })).ToBeVisibleAsync();
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Level = 1, Name = "Ustawienia" })).ToBeVisibleAsync();
        await Expect(Nav.GetByRole(AriaRole.Link, new() { Name = "Pulpit", Exact = true })).ToBeVisibleAsync();
        await Expect(Page.Locator("html")).ToHaveAttributeAsync("lang", "pl");

        await ReloadFromServerAsync();
        await Expect(Page.GetByLabel("Język", new() { Exact = true })).ToHaveValueAsync("pl");
        await Expect(Page.GetByLabel("Format daty", new() { Exact = true })).ToHaveValueAsync("dd.MM.yyyy");

        await Page.GotoAsync("/dashboard");
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Level = 2, Name = "Transakcje" })).ToBeVisibleAsync();
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = "Nowy", Exact = true })).ToBeVisibleAsync();

        await Page.GotoAsync("/settings");
        await Page.GetByLabel("Język", new() { Exact = true }).SelectOptionAsync("en");
        await SaveButton("Zapisz ustawienia").ClickAsync();
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Level = 1, Name = "Settings" })).ToBeVisibleAsync();
    }

    [Fact]
    public async Task FavoriteCurrencies_WhenReordered_ShouldKeepOrderInCurrencyPicker()
    {
        // Arrange
        await Page.GotoAsync("/settings");
        var chips = Page.Locator(".chips .chip");
        await chips.Nth(2).DragToAsync(chips.Nth(1), new() { Steps = 10 });
        // The drop lands once the preview has animated into place.
        await Expect(Page.Locator(".cdk-drag-preview")).ToHaveCountAsync(0);

        // Act
        await SaveButton().ClickAsync();

        // Assert
        await Expect(Saved).ToBeVisibleAsync();
        await ReloadFromServerAsync();
        await Expect(chips).ToHaveTextAsync([new Regex(@"^\s*EUR"), new Regex(@"^\s*GBP"), new Regex(@"^\s*PLN")]);

        await Page.GotoAsync("/dashboard");
        await Page.OpenNewAsync("Expense");
        var dialog = Page.GetByRole(AriaRole.Dialog);
        await Expect(dialog.GetByLabel("Currency", new() { Exact = true }).Locator("optgroup[label=\"Favorites\"] option")).ToHaveTextAsync(["EUR", "GBP", "PLN"]);
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Cancel", Exact = true }).ClickAsync();
        await Expect(dialog).ToBeHiddenAsync();
    }

    private ILocator SaveButton(string name = "Save settings") => Page.GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

    private ILocator DayHeader(string name) => Transactions.GetByRole(AriaRole.Rowheader, new() { Name = name, Exact = true });

    private async Task ReloadFromServerAsync()
    {
        await Page.EvaluateAsync($"() => localStorage.removeItem('{Constants.PreferencesKey}')");
        await Page.ReloadAsync();
    }
}
