using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Persistence;

public class AccountPersistenceTests(ITestOutputHelper testOutputHelper, PersistenceFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    [Fact]
    public async Task Add_WhenLedgerDoesNotExist_ThrowsException()
    {
        // Arrange
        var account = AccountOf(NewLedger(Guid.NewGuid()));
        var dbContext = GetContext();
        dbContext.Accounts.Add(account);

        // Act & Assert
        await Should.ThrowAsync<DbUpdateException>(() => dbContext.SaveChangesAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Add_SavesAccount()
    {
        // Arrange
        var timestamp = DateTimeOffset.UtcNow;

        // Act
        var ledger = await SeedLedgerAsync(GetContext());

        // Assert
        var result = await GetContext().Accounts.SingleAsync(x => x.Id == AccountOf(ledger).Id);
        result.ShouldSatisfyAllConditions(
            x => x.Name.ShouldBe("Cash"),
            x => x.LedgerId.ShouldBe(ledger.Id),
            x => x.CreatedAt.ShouldBeGreaterThanOrEqualTo(timestamp),
            x => x.UpdatedAt.ShouldBeNull());
    }

    [Fact]
    public async Task Add_WhenLedgerAlreadyHasAccountWithTheSameName_ThrowsConflictException()
    {
        // Arrange
        var ledger = await SeedLedgerAsync(GetContext());
        var other = GetContext();
        var ledgerWithoutAccountsLoaded = await other.Ledgers.SingleAsync(x => x.Id == ledger.Id);

        // Act & Assert
        other.Accounts.Add(ledgerWithoutAccountsLoaded.AddAccount("Cash", new Money(0, "EUR")));
        await Should.ThrowAsync<ConflictException>(() => other.SaveChangesAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Add_WhenAnotherLedgerHasAccountWithTheSameName_SavesAccount()
    {
        // Arrange
        await SeedLedgerAsync(GetContext());

        // Act
        var otherLedger = await SeedLedgerAsync(GetContext());

        // Assert
        (await GetContext().Accounts.AnyAsync(x => x.Id == AccountOf(otherLedger).Id)).ShouldBeTrue();
    }

    [Fact]
    public async Task Add_WhenAccountWithTheSameNameIsArchived_SavesAccount()
    {
        // Arrange
        var dbContext = GetContext();
        var ledger = await SeedLedgerAsync(dbContext);
        ledger.UpdateAccount(AccountOf(ledger), "Cash", isArchived: true);
        await dbContext.SaveChangesAsync(CancellationToken.None);

        // Act
        dbContext.Accounts.Add(ledger.AddAccount("Cash", new Money(0, "EUR")));
        await dbContext.SaveChangesAsync(CancellationToken.None);

        // Assert
        (await GetContext().Accounts.CountAsync(x => x.LedgerId == ledger.Id && x.Name == "Cash")).ShouldBe(2);
    }

    [Fact]
    public async Task Add_WhenCreatedAtIsSet_KeepsIt()
    {
        // Arrange
        var createdAt = new DateTimeOffset(2023, 9, 9, 17, 41, 55, 153, TimeSpan.Zero);
        var user = NewUser();
        var ledger = NewLedger(user.Id);
        var account = AccountOf(ledger);
        account.CreatedAt = createdAt;
        var dbContext = GetContext();

        // Act
        dbContext.AddRange(user, ledger);
        await dbContext.SaveChangesAsync(CancellationToken.None);

        // Assert
        (await GetContext().Accounts.SingleAsync(x => x.Id == account.Id)).CreatedAt.ShouldBe(createdAt);
    }

    [Fact]
    public async Task Add_WhenTransactionAmountExceedsPrecision_ThrowsException()
    {
        // Arrange
        var dbContext = GetContext();
        var ledger = await SeedLedgerAsync(dbContext);
        var tooLargeAmount = (decimal)Math.Pow(10, Constants.MoneyPrecision - Constants.MoneyDecimalPlaces);
        dbContext.AccountTransactions.Add(AccountTransaction.Create(AccountOf(ledger), new Money(tooLargeAmount, "EUR"), Date, null));

        // Act & Assert
        await Should.ThrowAsync<DbUpdateException>(() => dbContext.SaveChangesAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Delete_WhenAccountHasTransactions_DeletesTransactions()
    {
        // Arrange
        var dbContext = GetContext();
        var ledger = await SeedLedgerAsync(dbContext);
        var account = AccountOf(ledger);
        dbContext.AccountTransactions.Add(AccountTransaction.Create(account, new Money(100, "EUR"), Date, null));
        await dbContext.SaveChangesAsync(CancellationToken.None);

        // Act
        var other = GetContext();
        other.Accounts.Remove(await other.Accounts.SingleAsync(x => x.Id == account.Id));
        await other.SaveChangesAsync(CancellationToken.None);

        // Assert
        (await GetContext().AccountTransactions.AnyAsync(x => x.AccountId == account.Id)).ShouldBeFalse();
    }

    [Fact]
    public async Task Delete_WhenAccountHasTransfer_ThrowsException()
    {
        // Arrange
        var dbContext = GetContext();
        var ledger = await SeedLedgerAsync(dbContext);
        var source = AccountOf(ledger);
        dbContext.AccountTransfers.Add(AccountTransfer.Transfer(source, AccountOf(ledger, "Card"), new Money(100, "EUR"), Date, null));
        await dbContext.SaveChangesAsync(CancellationToken.None);

        // Act & Assert
        var other = GetContext();
        other.Accounts.Remove(await other.Accounts.SingleAsync(x => x.Id == source.Id));
        await Should.ThrowAsync<DbUpdateException>(() => other.SaveChangesAsync(CancellationToken.None));
    }

    [Fact]
    public async Task SaveChanges_WhenAccountIsModified_StampsUpdatedAt()
    {
        // Arrange
        var dbContext = GetContext();
        var ledger = await SeedLedgerAsync(dbContext);
        var account = AccountOf(ledger);

        // Act
        ledger.UpdateAccount(account, "Wallet", isArchived: false);
        dbContext.SaveChanges();

        // Assert
        (await GetContext().Accounts.SingleAsync(x => x.Id == account.Id)).UpdatedAt.ShouldNotBeNull();
    }

    [Fact]
    public async Task SaveChangesAsync_WhenAccountIsModified_StampsUpdatedAt()
    {
        // Arrange
        var dbContext = GetContext();
        var ledger = await SeedLedgerAsync(dbContext);
        var account = AccountOf(ledger);

        // Act
        ledger.UpdateAccount(account, "Wallet", isArchived: false);
        await dbContext.SaveChangesAsync(CancellationToken.None);

        // Assert
        (await GetContext().Accounts.SingleAsync(x => x.Id == account.Id)).UpdatedAt.ShouldNotBeNull();
    }
}
