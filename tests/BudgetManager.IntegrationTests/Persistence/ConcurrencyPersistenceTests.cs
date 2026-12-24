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
        var ledgerId = (await SeedLedgerAsync(GetContext())).Id;
        var first = GetContext();
        var second = GetContext();
        var firstLedger = await first.Ledgers.Include(x => x.Accounts).SingleAsync(x => x.Id == ledgerId);
        var secondLedger = await second.Ledgers.Include(x => x.Accounts).SingleAsync(x => x.Id == ledgerId);
        var accountId = AccountOf(firstLedger).Id;
        firstLedger.UpdateAccount(AccountOf(firstLedger), "First", isArchived: false);
        await first.SaveChangesAsync(CancellationToken.None);

        // Act
        secondLedger.UpdateAccount(AccountOf(secondLedger), "Second", isArchived: false);

        // Assert
        await Should.ThrowAsync<ConflictException>(() => second.SaveChangesAsync(CancellationToken.None));
        (await GetContext().Accounts.SingleAsync(x => x.Id == accountId)).Name.ShouldBe("First");
    }
}
