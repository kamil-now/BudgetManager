using System.Net;
using System.Net.Http.Json;
using BudgetManager.Api.Middlewares;
using BudgetManager.Api.Services;
using BudgetManager.Application.Commands;
using BudgetManager.Application.Models;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Api;

public class DemoTests(ITestOutputHelper testOutputHelper, ApiFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private const string DemoUrl = "/api/demo";

    [Fact]
    public async Task Start_WhenCalledAnonymously_ShouldSetSessionCookieUntilEndOfDemo()
    {
        // Act
        var response = await StartDemoAsync();

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var demo = await GetDemoAsync();
        var cookie = SetCookie(response, SessionAuthenticationHandler.CookieName);
        cookie.ShouldContain("httponly", Case.Insensitive);
        cookie.ShouldContain("path=/api", Case.Insensitive);
        var expires = DateTimeOffset.Parse(cookie.Split(';').Single(x => x.Trim().StartsWith("expires=", StringComparison.OrdinalIgnoreCase)).Split('=', 2)[1]);
        expires.ShouldBe(demo.ExpiresAt, TimeSpan.FromSeconds(2));
    }

    [Fact]
    public async Task Start_WhenCalled_ShouldIssueAntiforgeryTokenOfTheDemoUser()
    {
        // Act
        var response = await StartDemoAsync();

        // Assert
        SetCookie(response, AntiforgeryTokenMiddleware.CookieName).ShouldNotBeNullOrWhiteSpace();
        (await SwitchAsync(Guid.NewGuid())).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Switch_WhenUserIsInOwnDemo_ShouldMakeItCurrent_And_KeepAntiforgeryUsable()
    {
        // Arrange
        await StartDemoAsync();
        var demo = await GetDemoAsync();
        var target = demo.Users.ElementAt(1);

        // Act
        var response = await SwitchAsync(target.UserId);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        SetCookie(response, AntiforgeryTokenMiddleware.CookieName).ShouldNotBeNullOrWhiteSpace();
        (await GetDemoAsync()).CurrentUserId.ShouldBe(target.UserId);
        (await SwitchAsync(demo.Users.First().UserId)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Start_WhenCalledWithSessionOfAnotherDemo_ShouldEndThatDemo()
    {
        // Arrange
        await StartDemoAsync();
        var first = await GetDemoAsync();

        // Act
        await StartDemoAsync();

        // Assert
        DbContext.Users.Any(x => x.Id == first.CurrentUserId).ShouldBeFalse();
        (await GetDemoAsync()).CurrentUserId.ShouldNotBe(first.CurrentUserId);
    }

    [Fact]
    public async Task Get_WhenUserIsReal_ShouldReturnNoContent()
    {
        // Arrange
        await RegisterAndLogin();

        // Act
        var response = await Client.GetAsync(DemoUrl);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    private Task<HttpResponseMessage> StartDemoAsync() => Client.PostAsJsonAsync(DemoUrl, new StartDemoCommand("en"));

    private Task<HttpResponseMessage> SwitchAsync(Guid userId) => Client.PostAsJsonAsync($"{DemoUrl}/switch", new { userId });

    private async Task<DemoDTO> GetDemoAsync()
    {
        var response = await Client.GetAsync(DemoUrl);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<DemoDTO>()).ShouldNotBeNull();
    }

    private static string SetCookie(HttpResponseMessage response, string name)
        => response.Headers.GetValues("Set-Cookie").Single(x => x.StartsWith(name + "="));
}
