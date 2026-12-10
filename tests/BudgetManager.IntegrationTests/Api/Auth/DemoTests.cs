using System.Net;
using System.Net.Http.Json;
using BudgetManager.Api.Services;
using BudgetManager.Application.Commands;
using BudgetManager.Application.Models;
using BudgetManager.Application.Validators;
using BudgetManager.Common;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Api.Auth;

public class DemoTests(ITestOutputHelper testOutputHelper, ApiFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private const string DemoUrl = "/api/auth/demo";
    private const string LedgersUrl = "/api/ledgers";

    private async Task<HttpResponseMessage> StartDemoAsync()
    {
        SignOut();
        return await Client.PostAsync(DemoUrl, null);
    }

    private HttpClient FailingSeedingClient()
        => _fixture.CreateClient(builder => builder.ConfigureServices(services =>
            services.AddScoped<IRequestHandler<CreateDemoDataCommand>, FailingDemoDataHandler>()));

    private sealed class FailingDemoDataHandler : IRequestHandler<CreateDemoDataCommand>
    {
        public async Task Handle(CreateDemoDataCommand request, CancellationToken cancellationToken)
        {
            await Task.Yield();
            throw new ValidationException("Seeding failed.");
        }
    }

    [Fact]
    public async Task Demo_WhenAnonymous_ShouldReturnOk()
    {
        // Act
        var response = await StartDemoAsync();

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Demo_WhenAnonymous_ShouldSetHttpOnlySessionCookieThatExpires()
    {
        // Act
        var response = await StartDemoAsync();

        // Assert
        var cookie = response.Headers.GetValues("Set-Cookie").Last(x => x.StartsWith(SessionAuthenticationHandler.CookieName + "="));
        cookie.ShouldContain("httponly", Case.Insensitive);
        cookie.ShouldContain("secure", Case.Insensitive);
        cookie.ShouldContain("samesite=strict", Case.Insensitive);
        cookie.ShouldContain("path=/api", Case.Insensitive);
        cookie.ShouldContain("expires=", Case.Insensitive);
    }

    [Fact]
    public async Task Demo_WhenAnonymous_ShouldReturnDemoUserWithExpiry()
    {
        // Act
        var response = await StartDemoAsync();

        // Assert
        var user = (await response.Content.ReadFromJsonAsync<CurrentUserDTO>())!;
        user.Email.ShouldEndWith("@demo");
        user.ExpiresAt.ShouldNotBeNull();
        user.ExpiresAt.Value.ShouldBeGreaterThan(DateTimeOffset.UtcNow);
    }

    [Fact]
    public async Task Demo_WhenStarted_ShouldSignInToPersonalAndBusinessLedgers()
    {
        // Arrange
        await StartDemoAsync();

        // Act
        var ledgers = (await Client.GetFromJsonAsync<List<LedgerListItemDTO>>(LedgersUrl))!;

        // Assert
        ledgers.Select(x => x.Name).Order().ShouldBe(["Business", "Personal"]);
    }

    [Fact]
    public async Task Demo_WhenStartedTwice_ShouldNotShowTheFirstVisitorsLedgers()
    {
        // Arrange
        await StartDemoAsync();
        var firstLedgerId = (await Client.GetFromJsonAsync<List<LedgerListItemDTO>>(LedgersUrl))![0].Id;
        await StartDemoAsync();

        // Act
        var response = await Client.GetAsync($"{LedgersUrl}/{firstLedgerId}");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Demo_WhenSeedingFails_ShouldKeepNoUserAndNoSession()
    {
        // Arrange
        var users = await DbContext.Users.CountAsync();
        var sessions = await DbContext.Sessions.CountAsync();
        using var client = FailingSeedingClient();

        // Act
        var response = await client.PostAsync(DemoUrl, null);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await DbContext.Users.CountAsync()).ShouldBe(users);
        (await DbContext.Sessions.CountAsync()).ShouldBe(sessions);
    }

    [Fact]
    public async Task Demo_WhenSeedingFails_ShouldNotBreakTheNextStart()
    {
        // Arrange
        using var client = FailingSeedingClient();
        await client.PostAsync(DemoUrl, null);

        // Act
        var response = await client.PostAsync(DemoUrl, null);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Demo_WhenAntiforgeryHeaderIsMissing_ShouldReturnBadRequest()
    {
        // Arrange
        using var client = _fixture.CreatePlainClient();

        // Act
        var response = await client.PostAsync(DemoUrl, null);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }
}
