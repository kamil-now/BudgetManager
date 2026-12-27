using BudgetManager.Application.Commands;
using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Queries;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class GetDemoTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    [Fact]
    public async Task GetDemo_WhenUserIsDemoUser_ShouldReturnEndOfDemoAndUsersOfTheFileInOrder()
    {
        // Arrange
        var session = await StartDemoAsync();
        var preset = await _fixture.GetService<IPresets>(_testOutputHelper)!.ReadDemoUsersAsync("en", default);
        var userIds = await DemoUserIdsAsync(session.UserId);

        // Act
        var result = await Mediator.Send(new GetDemoQuery());

        // Assert
        result.ShouldNotBeNull().ShouldSatisfyAllConditions(
            x => x.ExpiresAt.ShouldBe(session.ExpiresAt, TimeSpan.FromMilliseconds(1)),
            x => x.CurrentUserId.ShouldBe(session.UserId),
            x => x.Users.Select(u => u.Title).ShouldBe(preset.Users.Select(u => u.Title)),
            x => x.Users.Select(u => u.Description).ShouldBe(preset.Users.Select(u => u.Description)),
            x => x.Users.Select(u => u.UserId).ShouldBe(userIds));
    }

    [Fact]
    public async Task GetDemo_WhenSwitchedToAnotherUser_ShouldReturnItAsCurrent()
    {
        // Arrange
        var session = await StartDemoAsync();
        var target = (await DemoUserIdsAsync(session.UserId))[1];
        await Mediator.Send(new SwitchDemoUserCommand(target));
        MockCurrentUserService.SignInAs(target);

        // Act
        var result = await Mediator.Send(new GetDemoQuery());

        // Assert
        result.ShouldNotBeNull().CurrentUserId.ShouldBe(target);
    }

    [Fact]
    public async Task GetDemo_WhenUserIsReal_ShouldReturnNull()
    {
        // Arrange
        await MockAuthenticatedUserAsync();

        // Act
        var result = await Mediator.Send(new GetDemoQuery());

        // Assert
        result.ShouldBeNull();
    }
}
