using System.Text.Json;
using BudgetManager.Domain.Models;
using Shouldly;
using static BudgetManager.IntegrationTests.TestDatabase;

namespace BudgetManager.IntegrationTests.Persistence;

public class AddDashboardPerBudgetMigrationTests
{
    private const string PreviousMigration = "20261228172623_AddBudgetSuccessor";

    [Fact]
    public async Task Migrate_WhenUserHasBudgets_ShouldGiveEachTheLayoutOfTheUser()
    {
        // Arrange
        var connectionString = CreateMigratedDatabase(PreviousMigration);
        var userId = Guid.NewGuid();
        var homeId = Guid.NewGuid();
        var tripId = Guid.NewGuid();
        await ExecuteAsync(connectionString, """
            INSERT INTO "Users" ("Id", "Email", "HashedPassword", "Theme", "DateFormat", "DefaultCurrency", "FavoriteCurrencies", "Language", "Dashboard", "CreatedAt")
            VALUES (@user, @email, 'hash', 'system', 'yyyy-MM-dd', 'EUR', 'EUR', 'en', '{"Columns":[{"Width":100,"Panels":[{"Name":"funds","Height":100}]}]}', now());
            INSERT INTO "Budgets" ("Id", "OwnerId", "Name", "CreatedAt") VALUES (@home, @user, 'Home', now()), (@trip, @user, 'Trip', now());
            """,
            ("user", userId), ("email", $"{userId}@email"), ("home", homeId), ("trip", tripId));

        // Act
        await MigrateAsync(connectionString);

        // Assert
        var rows = await QueryAsync(connectionString, """SELECT "Dashboards"::text FROM "Users" """);
        var dashboards = JsonSerializer.Deserialize<Dictionary<Guid, DashboardLayout>>((string)rows.ShouldHaveSingleItem()[0])!;
        dashboards.Keys.ShouldBe([homeId, tripId], ignoreOrder: true);
        dashboards.Values.ShouldAllBe(x => x.Columns.Single().Panels.Single().Name == "funds");
    }
}
