using System.Text.RegularExpressions;
using Shouldly;

namespace BudgetManager.E2E;

public class DeleteAccountTests(BrowserFixture browser) : PageTest(browser)
{
    [Fact]
    public async Task DeleteAccount_WhenPasswordIsWrong_ShouldRefuse_And_WhenCorrect_ShouldDeleteEverythingLocal()
    {
        // Arrange
        var email = await Page.RegisterAndCreateLedgerAsync();
        await Page.GotoAsync("/settings");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Delete account…" }).ClickAsync();
        var dialog = Page.GetByRole(AriaRole.Dialog, new() { Name = "Delete your account?" });
        await Expect(dialog).ToBeVisibleAsync();
        await Expect(dialog).ToContainTextAsync("This cannot be undone.");
        var password = dialog.GetByLabel("Enter your password to confirm");
        var delete = dialog.GetByRole(AriaRole.Button, new() { Name = "Delete account", Exact = true });

        // Act
        await password.FillAsync("not-the-password");
        await delete.ClickAsync();

        // Assert
        await Expect(dialog.GetByRole(AriaRole.Alert)).ToHaveTextAsync("The password is not correct.");
        await Expect(dialog).ToBeVisibleAsync();

        // Act
        await password.FillAsync(Constants.Password);
        await delete.ClickAsync();

        // Assert
        await Page.WaitForURLAsync(new Regex("/$"));
        await Page.GotoAsync("/dashboard");
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = "Sign in" })).ToBeVisibleAsync();
        (await Page.EvaluateAsync<string?>($"() => localStorage.getItem('{Constants.PreferencesKey}')")).ShouldBeNull();
        (await Page.EvaluateAsync<string?>($"() => localStorage.getItem('{Constants.LedgerIdKey}')")).ShouldBeNull();

        await Page.GetByLabel("Email", new() { Exact = true }).FillAsync(email);
        await Page.GetByLabel("Password", new() { Exact = true }).FillAsync(Constants.Password);
        await Page.GetByRole(AriaRole.Button, new() { Name = "Sign in" }).ClickAsync();
        await Expect(Page.GetByRole(AriaRole.Alert)).ToHaveTextAsync("Wrong email or password.");
    }

    [Fact]
    public async Task DeleteAccount_WhenExportIsClicked_ShouldDownloadFile_And_KeepDialogOpen()
    {
        // Arrange
        await Page.RegisterUserAsync();
        await Page.GotoAsync("/settings");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Delete account…" }).ClickAsync();
        var dialog = Page.GetByRole(AriaRole.Dialog, new() { Name = "Delete your account?" });

        // Act
        var download = await Page.RunAndWaitForDownloadAsync(() => dialog.GetByRole(AriaRole.Link, new() { Name = "Export data", Exact = true }).ClickAsync());

        // Assert
        download.SuggestedFilename.ShouldEndWith(".json");
        await Expect(dialog).ToBeVisibleAsync();
    }
}
