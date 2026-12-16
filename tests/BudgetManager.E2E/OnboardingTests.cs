using System.Text.RegularExpressions;

namespace BudgetManager.E2E;

public class OnboardingTests(BrowserFixture browser) : PageTest(browser)
{
    [Fact]
    public async Task Preferences_WhenBrowserIsEnUs_ShouldSuggestUsdUsDatesAndEnglish()
    {
        // Act
        await FillStepOneAsync(Page);

        // Assert
        await Expect(Page.GetByText("Step 2 of 2")).ToBeVisibleAsync();
        await Expect(Page.Locator("#pf-language")).ToHaveValueAsync("en");
        await Expect(Page.Locator("#pf-default-currency")).ToHaveValueAsync("USD");
        await Expect(Page.Locator("#pf-date-format")).ToHaveValueAsync("MM/dd/yyyy");
        await Expect(Page.Locator(".chips .chip")).ToHaveTextAsync(Chips("USD", "EUR", "PLN"));
    }

    [Fact]
    public async Task Preferences_WhenDefaultCurrencyChanges_ShouldPutItFirstAmongFavorites()
    {
        // Arrange
        await FillStepOneAsync(Page);

        // Act
        await Page.Locator("#pf-default-currency").SelectOptionAsync("EUR");

        // Assert
        await Expect(Page.Locator(".chips .chip")).ToHaveTextAsync(Chips("EUR", "USD", "PLN"));
    }

    [Fact]
    public async Task Preferences_WhenDarkThemeIsPicked_ShouldApplyItAtOnce()
    {
        // Arrange
        await FillStepOneAsync(Page);

        // Act
        await Page.GetByRole(AriaRole.Group, new() { Name = "Theme" }).GetByRole(AriaRole.Button, new() { Name = "Dark", Exact = true }).ClickAsync();

        // Assert
        await Expect(Page.Locator("html")).ToHaveAttributeAsync("data-theme", "dark");
    }

    [Fact]
    public async Task Preferences_WhenLanguageChanges_ShouldKeepWhatWasTypedInStepOne()
    {
        // Arrange
        var email = await FillStepOneAsync(Page);

        // Act
        await Page.Locator("#pf-language").SelectOptionAsync("pl");

        // Assert
        await Expect(Page.Locator("html")).ToHaveAttributeAsync("lang", "pl");
        await Expect(Page.GetByText("Krok 2 z 2")).ToBeVisibleAsync();
        await Page.GetByRole(AriaRole.Button, new() { Name = "Wstecz" }).ClickAsync();
        await Expect(Page.Locator("#name")).ToHaveValueAsync("Onboard Tester");
        await Expect(Page.Locator("#email")).ToHaveValueAsync(email);
        await Expect(Page.Locator("#password")).ToHaveValueAsync(Constants.Password);
    }

    [Fact]
    public async Task Register_WhenEmailExists_ShouldReturnToStepOneWithError()
    {
        // Arrange
        var email = TestData.UniqueEmail("dupe");
        await Page.GotoAsync("/");
        await Page.ApiAsync("POST", "/api/auth/register", new { email, password = Constants.Password, name = (string?)null });
        await FillStepOneAsync(Page, email);

        // Act
        await Page.GetByRole(AriaRole.Button, new() { Name = "Create account" }).ClickAsync();

        // Assert
        await Expect(Page.GetByRole(AriaRole.Alert)).ToHaveTextAsync("An account with this email already exists.");
        await Expect(Page.Locator("#email")).ToHaveValueAsync(email);
        await Expect(Page.GetByText("Step 1 of 2")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Preferences_WhenBrowserIsPlPl_ShouldSuggestPlnPolishDatesAndPolish()
    {
        // Arrange
        var page = await Browser.NewPageAsync(BrowserContexts.Desktop("pl-PL"), GetType().Name);

        // Act
        await FillStepOneAsync(page);

        // Assert
        await Expect(page.Locator("#pf-language")).ToHaveValueAsync("pl");
        await Expect(page.Locator("#pf-default-currency")).ToHaveValueAsync("PLN");
        await Expect(page.Locator("#pf-date-format")).ToHaveValueAsync("dd.MM.yyyy");
        await Expect(page.Locator(".chips .chip")).ToHaveTextAsync(Chips("PLN", "EUR", "USD"));
        await Browser.CloseAsync(page.Context);
    }

    private static Regex[] Chips(params string[] currencies) => [.. currencies.Select(c => new Regex($@"^\s*{c}"))];

    private static async Task<string> FillStepOneAsync(IPage page, string? email = null)
    {
        email ??= TestData.UniqueEmail("onboard");
        await page.GotoAsync("/register");
        await page.Locator("#name").FillAsync("Onboard Tester");
        await page.Locator("#email").FillAsync(email);
        await page.Locator("#password").FillAsync(Constants.Password);
        await page.Locator("#confirmPassword").FillAsync(Constants.Password);
        await page.Locator("form button[type=\"submit\"]").ClickAsync();
        await Expect(page.Locator("#pf-default-currency")).ToBeVisibleAsync();
        return email;
    }
}
