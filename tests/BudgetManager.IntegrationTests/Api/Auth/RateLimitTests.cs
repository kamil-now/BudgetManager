using System.Net;
using System.Net.Http.Json;
using System.Threading.RateLimiting;
using BudgetManager.Application.Commands;
using Microsoft.AspNetCore.Hosting;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Api.Auth;

public class RateLimitTests(ITestOutputHelper testOutputHelper, ApiFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    [Fact]
    public async Task Login_WhenLimitIsExceeded_ShouldReturnTooManyRequests()
    {
        // Arrange
        using var client = _fixture.CreateClient(builder => builder.UseSetting("AuthRateLimit:PermitLimit", "2"));
        var command = new LoginCommand($"unknown{Guid.NewGuid()}@email.com", "password");
        await client.PostAsJsonAsync("/api/auth/login", command);
        await client.PostAsJsonAsync("/api/auth/login", command);

        // Act
        var response = await client.PostAsJsonAsync("/api/auth/login", command);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public void ChainedLimiter_WhenDisposed_ShouldKeepTheSharedLimiterUsable()
    {
        // Arrange
        var options = new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromHours(1), QueueLimit = 0 };
        using var shared = new FixedWindowRateLimiter(options);
        var chained = RateLimiter.CreateChained(new FixedWindowRateLimiter(options), shared);

        // Act
        chained.Dispose();

        // Assert
        Should.NotThrow(() => shared.AttemptAcquire().Dispose());
    }

    [Fact]
    public async Task ImportUserData_WhenLimitIsExceeded_ShouldReturnTooManyRequests()
    {
        // Arrange
        using var client = _fixture.CreateClient(builder => builder.UseSetting("AuthRateLimit:PermitLimit", "4"));
        var user = new CreateUserCommand($"test{Guid.NewGuid()}@email.com", "password", "Test User");
        await client.PostAsJsonAsync("/api/auth/register", user);
        await client.PostAsJsonAsync("/api/auth/login", new LoginCommand(user.Email, user.Password));
        await client.PostAsJsonAsync("/api/users/me/import", new { });
        await client.PostAsJsonAsync("/api/users/me/import", new { });

        // Act
        var response = await client.PostAsJsonAsync("/api/users/me/import", new { });

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task Logout_WhenLimitIsExceeded_ShouldReturnTooManyRequests()
    {
        // Arrange
        using var client = _fixture.CreateClient(builder => builder.UseSetting("LogoutRateLimit:PermitLimit", "2"));
        await client.PostAsync("/api/auth/logout", null);
        await client.PostAsync("/api/auth/logout", null);

        // Act
        var response = await client.PostAsync("/api/auth/logout", null);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }
}
