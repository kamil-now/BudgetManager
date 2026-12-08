using System.Net;
using System.Net.Http.Json;
using BudgetManager.Api.Controllers;
using BudgetManager.Api.Services;
using BudgetManager.Application.Commands;
using BudgetManager.Application.Models;
using BudgetManager.Infrastructure.Persistence;
using Shouldly;
using Xunit.Abstractions;
using Xunit.Microsoft.DependencyInjection.Abstracts;

namespace BudgetManager.IntegrationTests.Api;

public abstract class BaseTest(ITestOutputHelper testOutputHelper, ApiFixture fixture) : TestBed<ApiFixture>(testOutputHelper, fixture)
{
    protected HttpClient Client => _fixture.GetService<HttpClient>(_testOutputHelper)
     ?? throw new InvalidOperationException($"{nameof(HttpClient)} is not registered in the service collection.");
    protected BrowserCookieHandler Browser => _fixture.GetService<BrowserCookieHandler>(_testOutputHelper)
     ?? throw new InvalidOperationException($"{nameof(BrowserCookieHandler)} is not registered in the service collection.");
    protected ApplicationDbContext DbContext => _fixture.GetService<ApplicationDbContext>(_testOutputHelper)
     ?? throw new InvalidOperationException($"{nameof(ApplicationDbContext)} is not registered in the service collection.");

    protected void SignOut() => Browser.Clear();

    protected void UseInvalidSession()
    {
        SignOut();
        Browser.Cookies.Add(new Cookie(SessionAuthenticationHandler.CookieName, "invalid_session", AuthController.SessionCookiePath, Client.BaseAddress!.Host));
    }

    protected async Task AssertPostFailsWhenUnauthorized(string endpoint)
    {
        SignOut();
        var response = await Client.PostAsJsonAsync(endpoint, new { });
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    protected async Task AssertUnauthorizedWhenSessionIsInvalid(string endpoint)
    {
        UseInvalidSession();
        var response = await Client.PostAsJsonAsync(endpoint, new { });

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    protected async Task<Guid> RegisterAndLogin()
    {
        var user = new CreateUserCommand($"test{Guid.NewGuid()}@email.com", "password", "Test User");
        var userId = await Register(user);
        await Login(new(user.Email, user.Password));
        return userId;
    }

    protected async Task<CreateUserCommand> RegisterAndLogin(UserPreferencesDTO? preferences)
    {
        var user = new CreateUserCommand($"test{Guid.NewGuid()}@email.com", "password", "Test User", preferences);
        await Register(user);
        await Login(new(user.Email, user.Password));
        return user;
    }

    protected async Task<Guid> Register(CreateUserCommand command)
    {
        var response = await Client.PostAsJsonAsync("/api/auth/register", command);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        var id = await response.Content.ReadFromJsonAsync<Guid>();

        id.ShouldNotBe(Guid.Empty);

        return id;
    }

    protected async Task<HttpResponseMessage> Login(LoginCommand command)
    {
        var response = await Client.PostAsJsonAsync("/api/auth/login", command);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        Browser.Cookies.GetCookies(new Uri(Client.BaseAddress!, AuthController.SessionCookiePath))[SessionAuthenticationHandler.CookieName].ShouldNotBeNull();

        return response;
    }
}
