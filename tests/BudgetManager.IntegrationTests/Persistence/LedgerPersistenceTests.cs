using BudgetManager.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Persistence;

public class LedgerPersistenceTests(ITestOutputHelper testOutputHelper, PersistenceFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    [Fact]
    public async Task Delete_WhenLedgerHasAccounts_ShouldDeleteAccounts()
    {
        // Arrange
        var user = NewUser();
        var ledger = Ledger.Create(user.Id, "Ledger", [("Cash", new(0, "EUR"))], []);
        await SaveAsync(user, ledger);

        // Act
        var other = GetContext();
        other.Ledgers.Remove(await other.Ledgers.SingleAsync(x => x.Id == ledger.Id));
        await other.SaveChangesAsync(CancellationToken.None);

        // Assert
        (await GetContext().Accounts.AnyAsync(x => x.LedgerId == ledger.Id)).ShouldBeFalse();
    }

    [Fact]
    public async Task Delete_WhenLedgerHasBudgets_ShouldDeleteBudgets()
    {
        // Arrange
        var user = NewUser();
        var ledger = Ledger.Create(user.Id, "Ledger", [], [("Budget", ["Food"])]);
        await SaveAsync(user, ledger);

        // Act
        var other = GetContext();
        other.Ledgers.Remove(await other.Ledgers.SingleAsync(x => x.Id == ledger.Id));
        await other.SaveChangesAsync(CancellationToken.None);

        // Assert
        (await GetContext().Budgets.AnyAsync(x => x.LedgerId == ledger.Id)).ShouldBeFalse();
    }

    private async Task SaveAsync(User user, Ledger ledger)
    {
        var dbContext = GetContext();
        dbContext.AddRange(user, ledger);
        await dbContext.SaveChangesAsync(CancellationToken.None);
    }
}
