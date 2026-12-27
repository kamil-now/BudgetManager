using BudgetManager.Application.Validators;
using BudgetManager.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Persistence;

public class DemoUserPersistenceTests(ITestOutputHelper testOutputHelper, PersistenceFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    [Fact]
    public async Task Remove_WhenUserIsDeleted_ShouldDeleteItsDemoRow()
    {
        // Arrange
        var userId = await SeedDemoUserAsync();

        // Act
        await GetContext().Users.Where(x => x.Id == userId).ExecuteDeleteAsync();

        // Assert
        (await GetContext().DemoUsers.AnyAsync(x => x.UserId == userId)).ShouldBeFalse();
    }

    [Fact]
    public async Task Add_WhenUserIsInAnotherDemo_ShouldThrowConflictException()
    {
        // Arrange
        var userId = await SeedDemoUserAsync();

        // Act & Assert
        var other = GetContext();
        other.Add(NewDemoUser(userId));
        await Should.ThrowAsync<ConflictException>(() => other.SaveChangesAsync(CancellationToken.None));
    }

    private async Task<Guid> SeedDemoUserAsync()
    {
        var user = NewUser();
        var dbContext = GetContext();
        dbContext.AddRange(user, NewDemoUser(user.Id));
        await dbContext.SaveChangesAsync(CancellationToken.None);
        return user.Id;
    }

    private static DemoUser NewDemoUser(Guid userId) => new()
    {
        DemoId = Guid.NewGuid(),
        UserId = userId,
        Description = "Description",
        Sequence = 0,
        ExpiresAt = DateTimeOffset.UtcNow.AddDays(1),
    };
}
