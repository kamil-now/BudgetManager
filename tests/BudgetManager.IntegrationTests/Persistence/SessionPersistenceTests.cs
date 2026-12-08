using BudgetManager.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Persistence;

public class SessionPersistenceTests(ITestOutputHelper testOutputHelper, PersistenceFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    [Fact]
    public async Task Add_WhenTokenHashIsDuplicated_ThrowsException()
    {
        // Arrange
        var user = NewUser();
        var hash = Guid.NewGuid().ToString("N");
        var dbContext = GetContext();
        dbContext.Users.Add(user);
        dbContext.Sessions.Add(NewSession(user.Id, hash));
        await dbContext.SaveChangesAsync(CancellationToken.None);

        // Act & Assert
        var other = GetContext();
        other.Sessions.Add(NewSession(user.Id, hash));
        await Should.ThrowAsync<DbUpdateException>(() => other.SaveChangesAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Remove_WhenUserHasSessions_DeletesThem()
    {
        // Arrange
        var user = NewUser();
        var dbContext = GetContext();
        dbContext.Users.Add(user);
        dbContext.Sessions.Add(NewSession(user.Id, Guid.NewGuid().ToString("N")));
        await dbContext.SaveChangesAsync(CancellationToken.None);

        // Act
        await GetContext().Users.Where(x => x.Id == user.Id).ExecuteDeleteAsync();

        // Assert
        (await GetContext().Sessions.AnyAsync(x => x.UserId == user.Id)).ShouldBeFalse();
    }

    private static User NewUser() => new()
    {
        Name = "Test User",
        Email = $"test@email{Guid.NewGuid()}",
        HashedPassword = "Test Hashed Password"
    };

    private static Session NewSession(Guid userId, string hash) => new()
    {
        UserId = userId,
        TokenHash = hash,
        ExpiresAt = DateTimeOffset.UtcNow.AddDays(1),
        Persistent = false
    };
}
