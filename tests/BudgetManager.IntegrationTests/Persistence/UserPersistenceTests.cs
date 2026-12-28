using BudgetManager.Application.Validators;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Persistence;

public class UserPersistenceTests(ITestOutputHelper testOutputHelper, PersistenceFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private const int BCryptHashLength = 60;

    [Fact]
    public async Task Add_WhenEmailIsDuplicated_ThrowsConflictException()
    {
        // Arrange
        var user = NewUser();
        var dbContext = GetContext();
        dbContext.Users.Add(user);
        await dbContext.SaveChangesAsync(CancellationToken.None);

        // Act & Assert
        var duplicate = NewUser();
        duplicate.Email = user.Email;
        var other = GetContext();
        other.Users.Add(duplicate);
        await Should.ThrowAsync<ConflictException>(() => other.SaveChangesAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Add_WhenHashedPasswordIsTooLong_ThrowsException()
    {
        // Arrange
        var user = NewUser();
        user.HashedPassword = new string('a', BCryptHashLength + 1);
        var dbContext = GetContext();
        dbContext.Users.Add(user);

        // Act & Assert
        await Should.ThrowAsync<DbUpdateException>(() => dbContext.SaveChangesAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Delete_WhenUserHasBudgets_ShouldDeleteBudgets()
    {
        // Arrange
        var budget = await SeedBudgetAsync(GetContext());

        // Act
        var other = GetContext();
        other.Users.Remove(await other.Users.SingleAsync(x => x.Id == budget.OwnerId));
        await other.SaveChangesAsync(CancellationToken.None);

        // Assert
        (await GetContext().Budgets.AnyAsync(x => x.Id == budget.Id)).ShouldBeFalse();
    }
}
