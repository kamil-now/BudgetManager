using System.Text;
using System.Text.Json.Nodes;

namespace BudgetManager.E2E;

public class ImportDataTests(BrowserFixture browser) : PageTest(browser)
{
    private ILocator Alert => Page.GetByRole(AriaRole.Alert);

    [Fact]
    public async Task ImportData_WhenFileIsExported_ShouldAddItsLedger()
    {
        // Arrange
        await Page.RegisterAndCreateLedgerAsync();
        var exported = await ExportAsync();
        await Page.GotoAsync("/settings");

        // Act
        await ImportAsync(exported.ToJsonString());

        // Assert
        await Expect(Page.GetByRole(AriaRole.Status).Filter(new() { HasText = "Data imported." })).ToBeInViewportAsync();
        await Expect(Page.LedgerNav().GetByRole(AriaRole.Button).Filter(new() { HasText = "Default Ledger" })).ToHaveCountAsync(2);
    }

    [Fact]
    public async Task ImportData_WhenLanguageOfFileDiffers_ShouldApplyIt_And_ShowResult()
    {
        // Arrange
        await Page.RegisterUserAsync();
        var exported = await ExportAsync();
        exported["data"]!["preferences"]!["language"] = "pl";
        await Page.GotoAsync("/settings");

        // Act
        await ImportAsync(exported.ToJsonString());

        // Assert
        await Expect(Page.GetByRole(AriaRole.Status).Filter(new() { HasText = "Dane zostały zaimportowane." })).ToBeInViewportAsync();
        await Expect(Page.GetByLabel("Język", new() { Exact = true })).ToHaveValueAsync("pl");
    }

    [Theory]
    [InlineData("not json", "This is not a file exported from Budget Manager.")]
    [InlineData("""{ "formatVersion": 0, "data": {} }""", "File format version 0 is not supported.")]
    public async Task ImportData_WhenFileIsInvalid_ShouldShowError(string content, string expectedError)
    {
        // Arrange
        await Page.RegisterUserAsync();
        await Page.GotoAsync("/settings");

        // Act
        await ImportAsync(content);

        // Assert
        await Expect(Alert).ToHaveTextAsync(expectedError);
    }

    [Fact]
    public async Task ImportData_WhenNoFileIsChosen_ShouldShowError()
    {
        // Arrange
        await Page.RegisterUserAsync();
        await Page.GotoAsync("/settings");

        // Act
        await Page.GetByRole(AriaRole.Button, new() { Name = "Import data", Exact = true }).ClickAsync();

        // Assert
        await Expect(Alert).ToHaveTextAsync("Choose a file.");
    }

    [Fact]
    public async Task Register_WhenFileIsExported_ShouldOpenDashboardWithItsLedger()
    {
        // Arrange
        await Page.RegisterAndCreateLedgerAsync();
        var exported = await ExportAsync();

        // Act
        await RegisterWithFileAsync(File(exported.ToJsonString()));

        // Assert
        await Page.WaitForURLAsync("**/dashboard");
        await Expect(Page.LedgerNav().GetByRole(AriaRole.Button).Filter(new() { HasText = "Default Ledger" })).ToHaveCountAsync(1);
    }

    [Fact]
    public async Task Register_WhenFileHasNoLedgers_ShouldOpenNewLedger()
    {
        // Arrange
        await Page.RegisterUserAsync();
        var exported = await ExportAsync();

        // Act
        await RegisterWithFileAsync(File(exported.ToJsonString()));

        // Assert
        await Page.WaitForURLAsync("**/new-ledger");
    }

    [Fact]
    public async Task Register_WhenPreferencesOfFileDiffer_ShouldApplyThem()
    {
        // Arrange
        await Page.RegisterUserAsync();
        var exported = await ExportAsync();
        exported["data"]!["preferences"]!["language"] = "pl";
        exported["data"]!["preferences"]!["defaultCurrency"] = "PLN";

        // Act
        await RegisterWithFileAsync(File(exported.ToJsonString()));

        // Assert
        await Page.WaitForURLAsync("**/new-ledger");
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Utwórz swoją księgę" })).ToBeVisibleAsync();
        await Page.GetByRole(AriaRole.Button, new() { Name = "Dalej" }).ClickAsync();
        await Page.GetByRole(AriaRole.Button, new() { Name = "Dalej" }).ClickAsync();
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Dodaj swoje konta" })).ToBeVisibleAsync();
        await Expect(Page.GetByLabel("Waluta").First).ToHaveValueAsync("PLN");
    }

    [Fact]
    public async Task Register_WhenFileIsInvalid_ShouldShowErrorInSettings()
    {
        // Act
        await RegisterWithFileAsync(File("not json"));

        // Assert
        await Page.WaitForURLAsync("**/settings");
        await Expect(Alert).ToHaveTextAsync("This is not a file exported from Budget Manager.");
        await Expect(Alert).ToBeInViewportAsync();
    }

    [Fact]
    public async Task Register_WhenFileIsTooLarge_ShouldShowError()
    {
        // Arrange
        await Page.FillRegistrationAsync(TestData.UniqueEmail());
        await ChooseFileAsync(new FilePayload { Name = "export.json", MimeType = "application/json", Buffer = new byte[(10 * 1024 * 1024) + 1] });

        // Act
        await Page.GetByRole(AriaRole.Button, new() { Name = "Create account" }).ClickAsync();

        // Assert
        await Expect(Alert).ToHaveTextAsync("The file is larger than 10 MB.");
    }

    [Fact]
    public async Task Register_WhenFileIsRemoved_ShouldContinueToPreferences()
    {
        // Arrange
        await Page.FillRegistrationAsync(TestData.UniqueEmail());
        await ChooseFileAsync(File("{}"));
        await Page.GetByRole(AriaRole.Button, new() { Name = "Remove file" }).ClickAsync();

        // Act
        await Page.GetByRole(AriaRole.Button, new() { Name = "Continue" }).ClickAsync();

        // Assert
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Your preferences" })).ToBeVisibleAsync();
    }

    private static FilePayload File(string content) => new() { Name = "export.json", MimeType = "application/json", Buffer = Encoding.UTF8.GetBytes(content) };

    private Task ChooseFileAsync(FilePayload file) =>
        Page.GetByLabel("Import exported data (optional)", new() { Exact = true }).SetInputFilesAsync(file);

    private async Task RegisterWithFileAsync(FilePayload file)
    {
        await Page.Context.ClearCookiesAsync();
        await Page.FillRegistrationAsync(TestData.UniqueEmail());
        await ChooseFileAsync(file);
        await Page.GetByRole(AriaRole.Button, new() { Name = "Create account" }).ClickAsync();
    }

    private Task<JsonNode> ExportAsync() => Page.ApiAsync<JsonNode>("GET", "/api/users/me/export");

    private async Task ImportAsync(string content)
    {
        await Page.GetByLabel("Exported file", new() { Exact = true }).SetInputFilesAsync(File(content));
        await Page.GetByRole(AriaRole.Button, new() { Name = "Import data", Exact = true }).ClickAsync();
    }
}
