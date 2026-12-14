using System.Text.RegularExpressions;
using Shouldly;

namespace BudgetManager.E2E;

public class AuthenticationTests(BrowserFixture browser) : PageTest(browser)
{
    [Fact]
    public async Task Register_WhenSignedOut_ShouldSignBackIn()
    {
        // Arrange
        var email = await Page.RegisterUserAsync();
        await Expect(Page).ToHaveURLAsync(new Regex("/new-ledger"));
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Create your ledger" })).ToBeVisibleAsync();
        await Expect(Page.GetByRole(AriaRole.Link, new() { Name = "Cancel", Exact = true })).ToHaveCountAsync(0);
        await Page.GetByRole(AriaRole.Button, new() { Name = "Sign out" }).ClickAsync();
        await Page.WaitForURLAsync(new Regex("/(login)?$"));
        await Page.GotoAsync("/dashboard");
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = "Sign in" })).ToBeVisibleAsync();

        // Act
        await Page.GetByLabel("Email", new() { Exact = true }).FillAsync(email);
        await Page.GetByLabel("Password", new() { Exact = true }).FillAsync(Constants.Password);
        await Page.GetByRole(AriaRole.Button, new() { Name = "Sign in" }).ClickAsync();

        // Assert
        await Page.WaitForURLAsync(new Regex("/(new-ledger|dashboard)"));
    }

    [Fact]
    public async Task Reload_WhenSignedIn_ShouldStaySignedIn_And_KeepNoCredentialReadableByScripts()
    {
        // Arrange
        await Page.RegisterUserAsync();

        // Act
        await Page.ReloadAsync();

        // Assert
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Create your ledger" })).ToBeVisibleAsync();
        var cookies = await Page.EvaluateAsync<string>("() => document.cookie");
        var storage = await Page.EvaluateAsync<string>("() => JSON.stringify({ ...localStorage, ...sessionStorage })");
        cookies.ShouldNotContain(Constants.SessionCookieName);
        storage.ShouldNotContain("token");
    }

    [Fact]
    public async Task Navigate_WhenSessionEndedElsewhere_ShouldSignOut()
    {
        // Arrange
        await Page.RegisterUserAsync();
        await Page.Context.ClearCookiesAsync(new() { Name = Constants.SessionCookieName });

        // Act
        await Page.GotoAsync("/dashboard");

        // Assert
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = "Sign in" })).ToBeVisibleAsync();
    }

    [Fact]
    public async Task SignIn_WhenPasswordIsWrong_ShouldShowError()
    {
        // Arrange
        await Page.GotoAsync("/");
        await Page.GetByLabel("Email", new() { Exact = true }).FillAsync("nobody@example.com");
        await Page.GetByLabel("Password", new() { Exact = true }).FillAsync("wrong-password");

        // Act
        await Page.GetByRole(AriaRole.Button, new() { Name = "Sign in" }).ClickAsync();

        // Assert
        await Expect(Page.GetByRole(AriaRole.Alert)).ToHaveTextAsync("Wrong email or password.");
    }
}
