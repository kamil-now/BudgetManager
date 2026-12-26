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

    private Task<JsonNode> ExportAsync() => Page.ApiAsync<JsonNode>("GET", "/api/users/me/export");

    private async Task ImportAsync(string content)
    {
        await Page.GetByLabel("Exported file", new() { Exact = true }).SetInputFilesAsync(new FilePayload { Name = "export.json", MimeType = "application/json", Buffer = Encoding.UTF8.GetBytes(content) });
        await Page.GetByRole(AriaRole.Button, new() { Name = "Import data", Exact = true }).ClickAsync();
    }
}
