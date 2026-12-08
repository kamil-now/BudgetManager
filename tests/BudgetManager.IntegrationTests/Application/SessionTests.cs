using BudgetManager.Application.Commands;
using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Models;
using BudgetManager.Application.Queries;
using BudgetManager.Application.Validators;
using BudgetManager.Domain.Entities;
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
        var stored = (await EntityStore.GetAsync<Session>(x => x.UserId == session.UserId)).Single();
        stored.TokenHash.ShouldBe(SessionTokens.Hash(session.Token));
        stored.TokenHash.ShouldNotBe(session.Token);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Login_WhenRememberMeIsGiven_ShouldStoreItOnTheSession(bool rememberMe)
    {
        // Act
        var session = await LoginAsync(rememberMe);

        // Assert
        (await EntityStore.GetAsync<Session>(x => x.UserId == session.UserId)).Single().Persistent.ShouldBe(rememberMe);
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
        var user = await Mediator.Send(new CreateUserCommand(email, Password, "Test User"));
        var expired = await EntityStore.CreateAsync(new Session
        {
            UserId = user.Id,
            TokenHash = SessionTokens.Hash(SessionTokens.Generate()),
            ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(-1),
            Persistent = false,
        });
        await EntityStore.SaveChangesAsync();

        // Act
        await Mediator.Send(new LoginCommand(email, Password));

        // Assert
        (await EntityStore.ExistsAsync<Session>(x => x.Id == expired.Id)).ShouldBeFalse();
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
        (await EntityStore.GetAsync<Session>(x => x.UserId == first.UserId)).Count().ShouldBe(2);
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
        var remaining = await EntityStore.GetAsync<Session>(x => x.UserId == ended.UserId);
        remaining.Single().TokenHash.ShouldBe(SessionTokens.Hash(other.Token));
    }

    [Theory]
    [InlineData("")]
    [InlineData("unknown")]
    public async Task Logout_WhenTokenIsUnknown_ShouldKeepSessions(string token)
    {
        // Arrange
        var session = await LoginAsync();

        // Act
        await Mediator.Send(new LogoutCommand(token));

        // Assert
        (await EntityStore.ExistsAsync<Session>(x => x.UserId == session.UserId)).ShouldBeTrue();
    }

    [Fact]
    public async Task GetCurrentUser_WhenUserIsSignedIn_ShouldReturnNameAndEmail()
    {
        // Arrange
        var email = $"test{Guid.NewGuid()}@email.com";
        var user = await Mediator.Send(new CreateUserCommand(email, Password, "Test User"));
        MockCurrentUserService.MockUserId = user.Id.ToString();

        // Act
        var current = await Mediator.Send(new GetCurrentUserQuery());

        // Assert
        current.ShouldBe(new CurrentUserDTO("Test User", email));
    }

    [Fact]
    public async Task GetCurrentUser_WhenUserIsNotSignedIn_ShouldThrowAuthenticationException()
    {
        // Arrange
        MockUnauthenticatedUser();

        // Act & Assert
        await Should.ThrowAsync<AuthenticationException>(() => Mediator.Send(new GetCurrentUserQuery()));
    }

    private async Task<SessionDTO> LoginAsync(bool rememberMe = false)
    {
        var email = $"test{Guid.NewGuid()}@email.com";
        await Mediator.Send(new CreateUserCommand(email, Password, "Test User"));
        return await Mediator.Send(new LoginCommand(email, Password, rememberMe));
    }
}
