using BudgetManager.Application.Commands;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class DeleteExpiredDemosTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    [Fact]
    public async Task DeleteExpiredDemos_WhenDemoIsExpired_ShouldDeleteItsUsersWithTheirData()
    {
        // Arrange
        var userIds = await StartExpiredDemoAsync();
        MockUnauthenticatedUser();

        // Act
        await Mediator.Send(new DeleteExpiredDemosCommand());

        // Assert
        (await DbContext.Users.AsNoTracking().CountAsync(x => userIds.Contains(x.Id))).ShouldBe(0);
        (await DbContext.Budgets.AsNoTracking().CountAsync(x => userIds.Contains(x.OwnerId))).ShouldBe(0);
        (await DbContext.AccountTransfers.AsNoTracking().CountAsync(x => userIds.Contains(x.Expense.Account.Budget.OwnerId))).ShouldBe(0);
        (await DbContext.DemoUsers.AsNoTracking().CountAsync(x => userIds.Contains(x.UserId))).ShouldBe(0);
    }

    [Fact]
    public async Task DeleteExpiredDemos_WhenDemoUserHasClosedBudget_ShouldDeleteIt()
    {
        // Arrange
        var userIds = await StartExpiredDemoAsync();
        var (closed, successor) = await SeedClosedBudgetAsync();
        MockUnauthenticatedUser();

        // Act
        await Mediator.Send(new DeleteExpiredDemosCommand());

        // Assert
        (await DbContext.Budgets.AsNoTracking().CountAsync(x => x.Id == closed || x.Id == successor || userIds.Contains(x.OwnerId))).ShouldBe(0);
    }

    [Fact]
    public async Task DeleteExpiredDemos_WhenDemoIsLive_ShouldKeepIt()
    {
        // Arrange
        await StartExpiredDemoAsync();
        var live = await StartDemoAsync();
        var liveUserIds = await DemoUserIdsAsync(live.UserId);
        MockUnauthenticatedUser();

        // Act
        await Mediator.Send(new DeleteExpiredDemosCommand());

        // Assert
        (await DbContext.Users.AsNoTracking().CountAsync(x => liveUserIds.Contains(x.Id))).ShouldBe(liveUserIds.Length);
    }

    [Fact]
    public async Task DeleteExpiredDemos_WhenUserIsReal_ShouldKeepIt()
    {
        // Arrange
        var realUser = await MockAuthenticatedUserAsync();
        await StartExpiredDemoAsync();
        MockUnauthenticatedUser();

        // Act
        await Mediator.Send(new DeleteExpiredDemosCommand());

        // Assert
        (await DbContext.Users.AsNoTracking().AnyAsync(x => x.Id == realUser)).ShouldBeTrue();
    }

    private async Task<Guid[]> StartExpiredDemoAsync()
    {
        var session = await StartDemoAsync();
        var userIds = await DemoUserIdsAsync(session.UserId);
        var expiredAt = DateTimeOffset.UtcNow.AddMinutes(-1);
        await DbContext.DemoUsers.Where(x => userIds.Contains(x.UserId)).ExecuteUpdateAsync(x => x.SetProperty(d => d.ExpiresAt, expiredAt));
        return userIds;
    }
}
