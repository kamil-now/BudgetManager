using BudgetManager.Application.Commands;
using BudgetManager.Application.Validators;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class SwitchDemoUserTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    [Fact]
    public async Task SwitchDemoUser_WhenUserIsInOwnDemo_ShouldMoveSessionToIt()
    {
        // Arrange
        var session = await StartDemoAsync();
        var target = (await DemoUserIdsAsync(session.UserId))[1];

        // Act
        var result = await Mediator.Send(new SwitchDemoUserCommand(target));

        // Assert
        var stored = await DbContext.Sessions.AsNoTracking().Include(x => x.User).SingleAsync(x => x.UserId == target);
        stored.User.Name.ShouldBe(result.Name);
        (await DbContext.Sessions.AsNoTracking().CountAsync(x => x.UserId == session.UserId)).ShouldBe(0);
    }

    [Fact]
    public async Task SwitchDemoUser_WhenUserIsInAnotherVisitorsDemo_ShouldThrowAuthorizationException()
    {
        // Arrange
        var other = await StartDemoAsync();
        var otherUser = (await DemoUserIdsAsync(other.UserId))[1];
        await StartDemoAsync();

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() => Mediator.Send(new SwitchDemoUserCommand(otherUser)));
    }

    [Fact]
    public async Task SwitchDemoUser_WhenUserIsReal_ShouldThrowAuthorizationException()
    {
        // Arrange
        var realUser = await MockAuthenticatedUserAsync();
        await StartDemoAsync();

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() => Mediator.Send(new SwitchDemoUserCommand(realUser)));
    }

    [Fact]
    public async Task SwitchDemoUser_WhenUserDoesNotExist_ShouldThrowAuthorizationException()
    {
        // Arrange
        await StartDemoAsync();

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() => Mediator.Send(new SwitchDemoUserCommand(Guid.NewGuid())));
    }

    [Fact]
    public async Task SwitchDemoUser_WhenCurrentUserIsReal_ShouldThrowAuthorizationException()
    {
        // Arrange
        var session = await StartDemoAsync();
        var demoUser = (await DemoUserIdsAsync(session.UserId))[1];
        await MockAuthenticatedUserAsync();

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() => Mediator.Send(new SwitchDemoUserCommand(demoUser)));
    }
}
