using BudgetManager.Application.Validators;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Persistence;

public class ConcurrencyPersistenceTests(ITestOutputHelper testOutputHelper, PersistenceFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    [Fact]
    public async Task SaveChangesAsync_WhenAccountWasModifiedByAnotherContext_ThrowsConflictExceptionAndKeepsTheFirstChange()
    {
        // Arrange
        var budgetId = (await SeedBudgetAsync(GetContext())).Id;
        var first = GetContext();
        var second = GetContext();
        var firstBudget = await first.Budgets.Include(x => x.Accounts).SingleAsync(x => x.Id == budgetId);
        var secondBudget = await second.Budgets.Include(x => x.Accounts).SingleAsync(x => x.Id == budgetId);
        var accountId = AccountOf(firstBudget).Id;
        firstBudget.UpdateAccount(AccountOf(firstBudget), "First", isArchived: false);
        await first.SaveChangesAsync(CancellationToken.None);

        // Act
        secondBudget.UpdateAccount(AccountOf(secondBudget), "Second", isArchived: false);

        // Assert
        await Should.ThrowAsync<ConflictException>(() => second.SaveChangesAsync(CancellationToken.None));
        (await GetContext().Accounts.SingleAsync(x => x.Id == accountId)).Name.ShouldBe("First");
    }
}
