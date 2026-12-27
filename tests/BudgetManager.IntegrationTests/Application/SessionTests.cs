using BudgetManager.Application.Commands;
using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Models;
using BudgetManager.Application.Queries;
using BudgetManager.Application.Validators;
using BudgetManager.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class SessionTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private const string Password = "password";

    private ISessionTokenGenerator SessionTokens => _fixture.GetService<ISessionTokenGenerator>(_testOutputHelper)
        ?? throw new InvalidOperationException($"{nameof(ISessionTokenGenerator)} is not registered in the service collection.");

    [Fact]
    public async Task Login_WhenCredentialsAreValid_ShouldStoreOnlyTheTokenHash()
    {
        // Act
        var session = await LoginAsync();

        // Assert
        var stored = await DbContext.Sessions.AsNoTracking().SingleAsync(x => x.UserId == session.UserId);
        stored.TokenHash.ShouldBe(SessionTokens.Hash(session.Token));
        stored.TokenHash.ShouldNotBe(session.Token);
    }

    [Fact]
    public async Task Login_WhenCredentialsAreValid_ShouldEndTheSessionAfterItsLifetime()
    {
        // Arrange
        var before = DateTimeOffset.UtcNow;

        // Act
        var session = await LoginAsync();

        // Assert
        session.ExpiresAt.ShouldBeInRange(before + SessionTokens.Lifetime, DateTimeOffset.UtcNow + SessionTokens.Lifetime);
    }

    [Theory]
    [InlineData("Test User")]
    [InlineData(null)]
    public async Task Login_WhenCredentialsAreValid_ShouldReturnNameOrEmail(string? name)
    {
        // Arrange
        var email = $"test{Guid.NewGuid()}@email.com";
        await Mediator.Send(new CreateUserCommand(email, Password, name));

        // Act
        var session = await Mediator.Send(new LoginCommand(email, Password));

        // Assert
        session.User.ShouldBe(new CurrentUserDTO(name ?? email, email));
    }

    [Fact]
    public async Task Login_WhenUserHasExpiredSession_ShouldDeleteIt()
    {
        // Arrange
        var email = $"test{Guid.NewGuid()}@email.com";
        var userId = await Mediator.Send(new CreateUserCommand(email, Password, "Test User"));
        var expired = new Session
        {
            UserId = userId,
            TokenHash = SessionTokens.Hash(SessionTokens.Generate()),
            ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(-1),
        };
        DbContext.Add(expired);
        await DbContext.SaveChangesAsync();

        // Act
        await Mediator.Send(new LoginCommand(email, Password));

        // Assert
        (await DbContext.Sessions.AnyAsync(x => x.Id == expired.Id)).ShouldBeFalse();
    }

    [Fact]
    public async Task Login_WhenUserHasAnotherSession_ShouldKeepIt()
    {
        // Arrange
        var email = $"test{Guid.NewGuid()}@email.com";
        await Mediator.Send(new CreateUserCommand(email, Password, "Test User"));
        var first = await Mediator.Send(new LoginCommand(email, Password));

        // Act
        await Mediator.Send(new LoginCommand(email, Password));

        // Assert
        (await DbContext.Sessions.CountAsync(x => x.UserId == first.UserId)).ShouldBe(2);
    }

    [Fact]
    public async Task Logout_WhenTokenIsValid_ShouldDeleteOnlyThatSession()
    {
        // Arrange
        var email = $"test{Guid.NewGuid()}@email.com";
        await Mediator.Send(new CreateUserCommand(email, Password, "Test User"));
        var ended = await Mediator.Send(new LoginCommand(email, Password));
        var other = await Mediator.Send(new LoginCommand(email, Password));

        // Act
        await Mediator.Send(new LogoutCommand(ended.Token));

        // Assert
        var remaining = await DbContext.Sessions.AsNoTracking().SingleAsync(x => x.UserId == ended.UserId);
        remaining.TokenHash.ShouldBe(SessionTokens.Hash(other.Token));
    }

    [Fact]
    public async Task Logout_WhenTokenIsUnknown_ShouldKeepSessions()
    {
        // Arrange
        var session = await LoginAsync();

        // Act
        await Mediator.Send(new LogoutCommand("unknown"));

        // Assert
        (await DbContext.Sessions.AnyAsync(x => x.UserId == session.UserId)).ShouldBeTrue();
    }

    [Fact]
    public async Task Logout_WhenSessionIsOfDemoUser_ShouldDeleteEveryUserOfTheDemo()
    {
        // Arrange
        var session = await StartDemoAsync();
        var userIds = await DemoUserIdsAsync(session.UserId);

        // Act
        await Mediator.Send(new LogoutCommand(session.Token));

        // Assert
        (await DbContext.Users.AsNoTracking().CountAsync(x => userIds.Contains(x.Id))).ShouldBe(0);
        (await DbContext.DemoUsers.AsNoTracking().CountAsync(x => userIds.Contains(x.UserId))).ShouldBe(0);
    }

    [Fact]
    public async Task Logout_WhenSessionIsOfDemoUser_ShouldKeepAnotherDemo()
    {
        // Arrange
        var other = await StartDemoAsync();
        var otherUserIds = await DemoUserIdsAsync(other.UserId);
        var session = await StartDemoAsync();

        // Act
        await Mediator.Send(new LogoutCommand(session.Token));

        // Assert
        (await DbContext.Users.AsNoTracking().CountAsync(x => otherUserIds.Contains(x.Id))).ShouldBe(otherUserIds.Length);
        (await DbContext.Sessions.AsNoTracking().AnyAsync(x => x.UserId == other.UserId)).ShouldBeTrue();
    }

    [Fact]
    public async Task Logout_WhenTokenIsEmpty_ShouldThrowValidationException()
    {
        // Act & Assert
        var ex = await Should.ThrowAsync<ValidationException>(() => Mediator.Send(new LogoutCommand(string.Empty)));
        ex.Message.ShouldBe("SessionToken cannot be empty.");
    }

    [Fact]
    public async Task GetCurrentUser_WhenUserIsSignedIn_ShouldReturnNameAndEmail()
    {
        // Arrange
        var email = $"test{Guid.NewGuid()}@email.com";
        var userId = await Mediator.Send(new CreateUserCommand(email, Password, "Test User"));
        MockCurrentUserService.MockUserId = userId.ToString();

        // Act
        var current = await Mediator.Send(new GetCurrentUserQuery());

        // Assert
        current.ShouldBe(new CurrentUserDTO("Test User", email));
    }

    private async Task<SessionDTO> LoginAsync()
    {
        var email = $"test{Guid.NewGuid()}@email.com";
        await Mediator.Send(new CreateUserCommand(email, Password, "Test User"));
        return await Mediator.Send(new LoginCommand(email, Password));
    }
}
