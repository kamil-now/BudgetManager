using BudgetManager.Application.Commands;
using BudgetManager.Application.Queries;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Entities;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class DemoUserTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private async Task<User> CreateUserAsync(string email, DateTimeOffset createdAt)
    {
        var user = await EntityStore.CreateAsync(new User
        {
            Name = "Test User",
            Email = email,
            HashedPassword = "Test Hashed Password",
            CreatedAt = createdAt
        });
        await EntityStore.SaveChangesAsync();
        return user;
    }

    private static string NewDemoEmail() => $"{Guid.NewGuid():N}{Constants.DemoEmailSuffix}";

    [Fact]
    public async Task CreateDemoUser_WhenCalled_ShouldCreateUserWithDemoEmail()
    {
        // Act
        var session = await Mediator.Send(new CreateDemoUserCommand());

        // Assert
        var user = await EntityStore.GetAsync<User>(session.UserId);
        user.Email.ShouldEndWith(Constants.DemoEmailSuffix);
    }

    [Fact]
    public async Task CreateDemoUser_WhenCalled_ShouldCreatePersistentSessionEndingAfterLifetime()
    {
        // Act
        var session = await Mediator.Send(new CreateDemoUserCommand());

        // Assert
        var stored = (await EntityStore.GetAsync<Session>(x => x.UserId == session.UserId)).ShouldHaveSingleItem();
        stored.Persistent.ShouldBeTrue();
        stored.ExpiresAt.ShouldBe(session.ExpiresAt, TimeSpan.FromMilliseconds(1));
        (stored.ExpiresAt - DateTimeOffset.UtcNow).ShouldBeInRange(TimeSpan.FromHours(Constants.DemoUserLifetimeHours - 1), TimeSpan.FromHours(Constants.DemoUserLifetimeHours));
    }

    [Fact]
    public async Task CreateDemoUser_WhenCalled_ShouldReturnNameEmailAndExpiry()
    {
        // Act
        var session = await Mediator.Send(new CreateDemoUserCommand());

        // Assert
        var user = await EntityStore.GetAsync<User>(session.UserId);
        session.User.Name.ShouldBe(Constants.DemoUserName);
        session.User.Email.ShouldBe(user.Email);
        session.User.ExpiresAt!.Value.ShouldBe(session.ExpiresAt, TimeSpan.FromMilliseconds(1));
    }

    [Fact]
    public async Task CreateDemoUser_WhenCalled_ShouldCreateDemoLedgersForTheNewUser()
    {
        // Act
        var session = await Mediator.Send(new CreateDemoUserCommand());

        // Assert
        (await EntityStore.GetAsync<Ledger>(x => x.OwnerId == session.UserId)).Select(x => x.Name).Order().ShouldBe(["Business", "Personal"]);
    }

    [Fact]
    public async Task CreateDemoUser_WhenMoreThanBatchExpired_ShouldDeleteOnlyBatchSize()
    {
        // Arrange
        for (var i = 0; i < Constants.DemoCleanupBatchSize + 2; i++)
        {
            await CreateUserAsync(NewDemoEmail(), DateTimeOffset.UtcNow.AddHours(-25));
        }
        var before = await ExpiredDemoUsersAsync();

        // Act
        await Mediator.Send(new CreateDemoUserCommand());

        // Assert
        (await ExpiredDemoUsersAsync()).ShouldBe(before - Constants.DemoCleanupBatchSize);
    }

    [Fact]
    public async Task CreateDemoUser_WhenMoreThanBatchExpired_ShouldDeleteTheOldestFirst()
    {
        // Arrange
        var oldest = DateTimeOffset.UtcNow.AddDays(-100);
        var users = new List<User>();
        for (var i = 0; i <= Constants.DemoCleanupBatchSize; i++)
        {
            users.Add(await CreateUserAsync(NewDemoEmail(), oldest.AddMinutes(i)));
        }

        // Act
        await Mediator.Send(new CreateDemoUserCommand());

        // Assert
        var oldestId = users[0].Id;
        var newestId = users[^1].Id;
        (await EntityStore.ExistsAsync<User>(x => x.Id == oldestId)).ShouldBeFalse();
        (await EntityStore.ExistsAsync<User>(x => x.Id == newestId)).ShouldBeTrue();
    }

    private async Task<int> ExpiredDemoUsersAsync()
    {
        var limit = DateTimeOffset.UtcNow.AddHours(-Constants.DemoUserLifetimeHours);
        return (await EntityStore.GetAsync<User>(x => x.Email.EndsWith(Constants.DemoEmailSuffix) && x.CreatedAt <= limit)).Count();
    }

    [Fact]
    public async Task CreateDemoUser_WhenCalledTwice_ShouldCreateTwoUsers()
    {
        // Act
        var first = await Mediator.Send(new CreateDemoUserCommand());
        var second = await Mediator.Send(new CreateDemoUserCommand());

        // Assert
        second.UserId.ShouldNotBe(first.UserId);
        second.User.Email.ShouldNotBe(first.User.Email);
    }

    [Fact]
    public async Task CreateDemoUser_WhenDemoUserExpired_ShouldDeleteItWithItsLedgers()
    {
        // Arrange
        var expired = await CreateUserAsync(NewDemoEmail(), DateTimeOffset.UtcNow.AddHours(-25));
        MockCurrentUserService.MockUserId = expired.Id.ToString();
        await SeedLedgerAsync();

        // Act
        await Mediator.Send(new CreateDemoUserCommand());

        // Assert
        (await EntityStore.ExistsAsync<User>(x => x.Id == expired.Id)).ShouldBeFalse();
        (await EntityStore.ExistsAsync<Ledger>(x => x.OwnerId == expired.Id)).ShouldBeFalse();
    }

    [Fact]
    public async Task CreateDemoUser_WhenDemoUserHasNotExpired_ShouldKeepIt()
    {
        // Arrange
        var active = await CreateUserAsync(NewDemoEmail(), DateTimeOffset.UtcNow.AddHours(-23));

        // Act
        await Mediator.Send(new CreateDemoUserCommand());

        // Assert
        (await EntityStore.ExistsAsync<User>(x => x.Id == active.Id)).ShouldBeTrue();
    }

    [Fact]
    public async Task CreateDemoUser_WhenRegularUserIsOlderThanLifetime_ShouldKeepIt()
    {
        // Arrange
        var regular = await CreateUserAsync($"test{Guid.NewGuid()}@email.com", DateTimeOffset.UtcNow.AddDays(-30));

        // Act
        await Mediator.Send(new CreateDemoUserCommand());

        // Assert
        (await EntityStore.ExistsAsync<User>(x => x.Id == regular.Id)).ShouldBeTrue();
    }

    [Fact]
    public async Task GetCurrentUser_WhenUserIsDemo_ShouldReturnExpiry()
    {
        // Arrange
        var createdAt = DateTimeOffset.UtcNow.AddHours(-1);
        var demo = await CreateUserAsync(NewDemoEmail(), createdAt);
        MockCurrentUserService.MockUserId = demo.Id.ToString();

        // Act
        var current = await Mediator.Send(new GetCurrentUserQuery());

        // Assert
        current.ExpiresAt!.Value.ShouldBe(createdAt.AddHours(Constants.DemoUserLifetimeHours), TimeSpan.FromMilliseconds(1));
    }

    [Fact]
    public async Task GetCurrentUser_WhenUserIsRegular_ShouldReturnNoExpiry()
    {
        // Arrange
        await MockAuthenticatedUserAsync();

        // Act
        var current = await Mediator.Send(new GetCurrentUserQuery());

        // Assert
        current.ExpiresAt.ShouldBeNull();
    }

    [Fact]
    public async Task Login_WhenEmailIsDemoUser_ShouldThrowAuthenticationException()
    {
        // Arrange
        var session = await Mediator.Send(new CreateDemoUserCommand());

        // Act & Assert
        await Should.ThrowAsync<AuthenticationException>(() => Mediator.Send(new LoginCommand(session.User.Email, "password")));
    }
}
