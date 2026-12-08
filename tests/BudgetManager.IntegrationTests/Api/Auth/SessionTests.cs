using System.Net;
using System.Net.Http.Json;
using BudgetManager.Api.Middlewares;
using BudgetManager.Api.Services;
using BudgetManager.Application.Commands;
using BudgetManager.Application.Models;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Api.Auth;

public class SessionTests(ITestOutputHelper testOutputHelper, ApiFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private const string LoginUrl = "/api/auth/login";
    private const string LogoutUrl = "/api/auth/logout";
    private const string MeUrl = "/api/users/me";
    private const string LedgersUrl = "/api/ledgers";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Login_WhenCredentialsAreValid_ShouldSetHttpOnlySessionCookie(bool rememberMe)
    {
        // Act
        var (response, _) = await RegisterAndSignInAsync(rememberMe);

        // Assert
        var cookie = SetCookie(response, SessionAuthenticationHandler.CookieName);
        cookie.ShouldContain("httponly", Case.Insensitive);
        cookie.ShouldContain("secure", Case.Insensitive);
        cookie.ShouldContain("samesite=strict", Case.Insensitive);
        cookie.ShouldContain("path=/api", Case.Insensitive);
        cookie.Contains("expires=", StringComparison.OrdinalIgnoreCase).ShouldBe(rememberMe);
    }

    [Fact]
    public async Task Login_WhenCredentialsAreValid_ShouldReturnNameAndEmail()
    {
        // Act
        var (response, user) = await RegisterAndSignInAsync();

        // Assert
        (await response.Content.ReadFromJsonAsync<CurrentUserDTO>()).ShouldBe(new CurrentUserDTO(user.Name!, user.Email));
    }

    [Fact]
    public async Task Login_WhenCredentialsAreValid_ShouldSetReadableAntiforgeryCookie()
    {
        // Act
        var (response, _) = await RegisterAndSignInAsync();

        // Assert
        var cookie = SetCookie(response, AntiforgeryTokenMiddleware.CookieName);
        cookie.ShouldNotContain("httponly", Case.Insensitive);
        cookie.ShouldContain("samesite=strict", Case.Insensitive);
    }

    [Fact]
    public async Task GetMe_WhenSignedIn_ShouldReturnNameAndEmail()
    {
        // Arrange
        var (_, user) = await RegisterAndSignInAsync();

        // Act
        var response = await Client.GetAsync(MeUrl);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<CurrentUserDTO>()).ShouldBe(new CurrentUserDTO(user.Name!, user.Email));
    }

    [Fact]
    public async Task GetMe_WhenSessionIsInvalid_ShouldReturnUnauthorized()
    {
        // Arrange
        UseInvalidSession();

        // Act
        var response = await Client.GetAsync(MeUrl);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task GetMe_WhenSessionExpired_ShouldReturnUnauthorized()
    {
        // Arrange
        var (_, user) = await RegisterAndSignInAsync();
        var session = DbContext.Sessions.Single(x => x.User.Email == user.Email);
        session.ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(-1);
        await DbContext.SaveChangesAsync();

        // Act
        var response = await Client.GetAsync(MeUrl);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Logout_WhenSignedIn_ShouldEndSession_And_ClearCookie()
    {
        // Arrange
        await RegisterAndSignInAsync();
        var sessionCookie = Browser.Cookies.GetCookieHeader(new Uri(Client.BaseAddress!, MeUrl));

        // Act
        var response = await Client.PostAsync(LogoutUrl, null);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        SetCookie(response, SessionAuthenticationHandler.CookieName).ShouldContain("expires=Thu, 01 Jan 1970", Case.Insensitive);
        using var replay = new HttpRequestMessage(HttpMethod.Get, MeUrl);
        replay.Headers.Add("Cookie", sessionCookie);
        using var client = _fixture.CreatePlainClient();
        (await client.SendAsync(replay)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Logout_WhenSignedOut_ShouldReturnNoContent()
    {
        // Arrange
        SignOut();

        // Act
        var response = await Client.PostAsync(LogoutUrl, null);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Logout_WhenUserWasDeleted_ShouldReturnNoContent()
    {
        // Arrange
        await RegisterAndSignInAsync();
        using var delete = new HttpRequestMessage(HttpMethod.Delete, MeUrl) { Content = JsonContent.Create(new DeleteUserCommand("password")) };
        (await Client.SendAsync(delete)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        // Act
        var response = await Client.PostAsync(LogoutUrl, null);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Post_WhenAntiforgeryHeaderIsMissing_ShouldReturnBadRequest()
    {
        // Arrange
        await RegisterAndSignInAsync();
        using var request = new HttpRequestMessage(HttpMethod.Post, LedgersUrl) { Content = JsonContent.Create(new { }) };
        request.Headers.Add("Cookie", Browser.Cookies.GetCookieHeader(new Uri(Client.BaseAddress!, LedgersUrl)));
        using var client = _fixture.CreatePlainClient();

        // Act
        var response = await client.SendAsync(request);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Post_WhenAntiforgeryTokenWasIssuedBeforeSignIn_ShouldReturnBadRequest()
    {
        // Arrange
        SignOut();
        var anonymousToken = await AntiforgeryTokenAsync();
        await RegisterAndSignInAsync();
        using var request = new HttpRequestMessage(HttpMethod.Post, LedgersUrl) { Content = JsonContent.Create(new { }) };
        request.Headers.Add("Cookie", Browser.Cookies.GetCookieHeader(new Uri(Client.BaseAddress!, LedgersUrl)));
        request.Headers.Add(AntiforgeryTokenMiddleware.HeaderName, anonymousToken);
        using var client = _fixture.CreatePlainClient();

        // Act
        var response = await client.SendAsync(request);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Login_WhenAntiforgeryHeaderIsMissing_ShouldReturnBadRequest()
    {
        // Arrange
        using var client = _fixture.CreatePlainClient();

        // Act
        var response = await client.PostAsJsonAsync(LoginUrl, new LoginCommand($"test{Guid.NewGuid()}@email.com", "password"));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    private async Task<(HttpResponseMessage Response, CreateUserCommand User)> RegisterAndSignInAsync(bool rememberMe = false)
    {
        SignOut();
        var user = new CreateUserCommand($"test{Guid.NewGuid()}@email.com", "password", "Test User");
        await Register(user);
        return (await Login(new LoginCommand(user.Email, user.Password, rememberMe)), user);
    }

    private async Task<string> AntiforgeryTokenAsync()
    {
        (await Client.GetAsync(MeUrl)).Dispose();
        return Browser.AntiforgeryToken(new Uri(Client.BaseAddress!, MeUrl))!;
    }

    private static string SetCookie(HttpResponseMessage response, string name)
        => response.Headers.GetValues("Set-Cookie").Last(x => x.StartsWith(name + "="));
}
