using Shouldly;
using static BudgetManager.IntegrationTests.TestDatabase;

namespace BudgetManager.IntegrationTests.Persistence;

public class ReplaceLedgersWithBudgetsMigrationTests
{
    private const string PreviousMigration = "20261227092632_AddDemo";

    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly Guid LedgerId = Guid.NewGuid();
    private static readonly Guid CashId = Guid.NewGuid();
    private static readonly Guid EverydayId = Guid.NewGuid();
    private static readonly Guid GoalsId = Guid.NewGuid();
    private static readonly Guid FoodId = Guid.NewGuid();
    private static readonly Guid RentId = Guid.NewGuid();
    private static readonly Guid SavingsId = Guid.NewGuid();
    private static readonly Guid ArchivedId = Guid.NewGuid();

    [Fact]
    public async Task Migrate_WhenLedgerHasBudgets_ShouldMoveFundsToItInOrder_And_PutArchivedFundsLast()
    {
        // Arrange
        var connectionString = await SeedAtPreviousMigrationAsync();

        // Act
        await MigrateAsync(connectionString);

        // Assert
        var funds = await QueryAsync(connectionString, """SELECT "Id", "BudgetId", "Sequence" FROM "Funds" ORDER BY "Sequence" """);
        funds.Select(x => ((Guid)x[0], (Guid)x[1], (int)x[2])).ShouldBe([
            (SavingsId, LedgerId, 0),
            (FoodId, LedgerId, 1),
            (RentId, LedgerId, 2),
            (ArchivedId, LedgerId, 3)]);
    }

    [Fact]
    public async Task Migrate_WhenLedgerExists_ShouldKeepItAsBudget()
    {
        // Arrange
        var connectionString = await SeedAtPreviousMigrationAsync();

        // Act
        await MigrateAsync(connectionString);

        // Assert
        var budgets = await QueryAsync(connectionString, """SELECT "Id", "OwnerId", "Name" FROM "Budgets" """);
        budgets.Select(x => ((Guid)x[0], (Guid)x[1], (string)x[2])).ShouldBe([(LedgerId, UserId, "Home")]);
    }

    [Fact]
    public async Task Migrate_WhenLedgerHasAccounts_ShouldKeepThemUnderTheBudget()
    {
        // Arrange
        var connectionString = await SeedAtPreviousMigrationAsync();

        // Act
        await MigrateAsync(connectionString);

        // Assert
        var accounts = await QueryAsync(connectionString, """SELECT "Id", "BudgetId" FROM "Accounts" """);
        accounts.Select(x => ((Guid)x[0], (Guid)x[1])).ShouldBe([(CashId, LedgerId)]);
    }

    [Fact]
    public async Task Migrate_WhenDashboardHasBudgetsPanel_ShouldRenameItToFunds()
    {
        // Arrange
        var connectionString = await SeedAtPreviousMigrationAsync();

        // Act
        await MigrateAsync(connectionString);

        // Assert
        var dashboards = await QueryAsync(connectionString, """SELECT "Dashboards"::text FROM "Users" """);
        var json = (string)dashboards.ShouldHaveSingleItem()[0];
        json.ShouldContain("\"funds\"");
        json.ShouldNotContain("\"budgets\"");
    }

    private static async Task<string> SeedAtPreviousMigrationAsync()
    {
        var connectionString = CreateMigratedDatabase(PreviousMigration);
        await ExecuteAsync(connectionString, """
            INSERT INTO "Users" ("Id", "Email", "HashedPassword", "Theme", "DateFormat", "DefaultCurrency", "FavoriteCurrencies", "Language", "Dashboard", "CreatedAt")
            VALUES (@user, @email, 'hash', 'system', 'default', 'EUR', 'EUR', 'en', '{"Columns":[{"Width":100,"Panels":[{"Name":"budgets","Height":100}]}]}', now());
            INSERT INTO "Ledgers" ("Id", "OwnerId", "Name", "CreatedAt") VALUES (@ledger, @user, 'Home', now());
            INSERT INTO "Accounts" ("Id", "LedgerId", "Name", "IsArchived", "Sequence", "CreatedAt") VALUES (@cash, @ledger, 'Cash', false, 0, now());
            INSERT INTO "Budgets" ("Id", "LedgerId", "Name", "Sequence", "CreatedAt") VALUES (@everyday, @ledger, 'Everyday', 1, now()), (@goals, @ledger, 'Goals', 0, now());
            INSERT INTO "Funds" ("Id", "BudgetId", "Name", "IsArchived", "Sequence", "CreatedAt")
            VALUES (@food, @everyday, 'Food', false, 0, now()), (@rent, @everyday, 'Rent', false, 1, now()), (@savings, @goals, 'Savings', false, 0, now()), (@archived, @goals, 'Old', true, 0, now());
            """,
            ("user", UserId), ("email", $"{UserId}@email"), ("ledger", LedgerId), ("cash", CashId),
            ("everyday", EverydayId), ("goals", GoalsId), ("food", FoodId), ("rent", RentId), ("savings", SavingsId), ("archived", ArchivedId));

        return connectionString;
    }
}
