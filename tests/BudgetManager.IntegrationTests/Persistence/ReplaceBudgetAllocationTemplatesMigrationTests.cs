using Npgsql;
using Shouldly;

namespace BudgetManager.IntegrationTests.Persistence;

public class ReplaceBudgetAllocationTemplatesMigrationTests
{
    private const string PreviousMigration = "20261211182417_AddAllocationRemainderStep";

    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly Guid LedgerId = Guid.NewGuid();
    private static readonly Guid HomeId = Guid.NewGuid();
    private static readonly Guid TravelId = Guid.NewGuid();
    private static readonly Guid FoodId = Guid.NewGuid();
    private static readonly Guid RentId = Guid.NewGuid();
    private static readonly Guid FlightsId = Guid.NewGuid();
    private static readonly Guid SalaryId = Guid.NewGuid();
    private static readonly Guid BonusId = Guid.NewGuid();
    private static readonly Guid RentLineId = Guid.NewGuid();
    private static readonly Guid FoodLineId = Guid.NewGuid();
    private static readonly Guid RestLineId = Guid.NewGuid();
    private static readonly Guid OldLedgerTemplateId = Guid.NewGuid();

    [Fact]
    public async Task Up_WhenBudgetTemplatesExist_ShouldCreateLedgerTemplatesNamedAfterBudgetAndTemplate()
    {
        // Arrange
        var connectionString = await SeedAtPreviousMigrationAsync();

        // Act
        await TestDatabase.MigrateAsync(connectionString);

        // Assert
        var names = await QueryAsync(connectionString, """SELECT "Id", "LedgerId", "Name" FROM "LedgerAllocationTemplates" ORDER BY "Name" """);
        names.Select(x => ((Guid)x[0], (Guid)x[1], (string)x[2])).ShouldBe([
            (BonusId, LedgerId, "Home – Bonus"),
            (SalaryId, LedgerId, "Home – Salary")]);
    }

    [Fact]
    public async Task Up_WhenBudgetTemplatesExist_ShouldKeepTheirStepsOnTheSameFunds()
    {
        // Arrange
        var connectionString = await SeedAtPreviousMigrationAsync();

        // Act
        await TestDatabase.MigrateAsync(connectionString);

        // Assert
        var lines = await QueryAsync(
            connectionString,
            """SELECT "Id", "LedgerAllocationTemplateId", "FundId", "Sequence", "Type", "Amount", "Percent" FROM "LedgerAllocationTemplateLines" ORDER BY "Sequence" """);
        lines.Select(x => ((Guid)x[0], (Guid)x[1], (Guid)x[2], (int)x[3], (int)x[4], x[5] as decimal?, x[6] as decimal?)).ShouldBe([
            (RentLineId, SalaryId, RentId, 0, 0, (decimal?)800m, (decimal?)null),
            (FoodLineId, SalaryId, FoodId, 1, 1, (decimal?)null, (decimal?)10m),
            (RestLineId, SalaryId, FoodId, 2, 2, (decimal?)null, (decimal?)null)]);
    }

    [Fact]
    public async Task Up_WhenLedgerTemplatesSplitBetweenBudgets_ShouldDropThem()
    {
        // Arrange
        var connectionString = await SeedAtPreviousMigrationAsync();

        // Act
        await TestDatabase.MigrateAsync(connectionString);

        // Assert
        var dropped = await QueryAsync(connectionString, """SELECT 1 FROM "LedgerAllocationTemplates" WHERE "Id" = @id""", ("id", OldLedgerTemplateId));
        dropped.ShouldBeEmpty();
    }

    private static async Task<string> SeedAtPreviousMigrationAsync()
    {
        var connectionString = TestDatabase.CreateMigratedDatabase(PreviousMigration);
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO "Users" ("Id", "Email", "HashedPassword", "Theme", "DateFormat", "DefaultCurrency", "FavoriteCurrencies", "Language", "Dashboard", "CreatedAt")
            VALUES (@user, @email, 'hash', 'system', 'default', 'EUR', 'EUR', 'en', '{"Columns":[]}', now());
            INSERT INTO "Ledgers" ("Id", "OwnerId", "Name", "CreatedAt") VALUES (@ledger, @user, 'Ledger', now());
            INSERT INTO "Budgets" ("Id", "LedgerId", "Name", "CreatedAt") VALUES (@home, @ledger, 'Home', now()), (@travel, @ledger, 'Travel', now());
            INSERT INTO "Funds" ("Id", "BudgetId", "Name", "IsArchived", "Sequence", "CreatedAt")
            VALUES (@food, @home, 'Food', false, 0, now()), (@rent, @home, 'Rent', false, 1, now()), (@flights, @travel, 'Flights', false, 0, now());
            INSERT INTO "AllocationTemplates" ("Id", "BudgetId", "Name", "CreatedAt") VALUES (@salary, @home, 'Salary', now()), (@bonus, @home, 'Bonus', now());
            INSERT INTO "AllocationTemplateLines" ("Id", "AllocationTemplateId", "FundId", "Sequence", "Type", "Amount", "Percent", "CreatedAt")
            VALUES (@rentLine, @salary, @rent, 0, 0, 800, NULL, now()),
                   (@foodLine, @salary, @food, 1, 1, NULL, 10, now()),
                   (@restLine, @salary, @food, 2, 2, NULL, NULL, now());
            INSERT INTO "LedgerAllocationTemplates" ("Id", "LedgerId", "Name", "CreatedAt") VALUES (@oldTemplate, @ledger, 'Split', now());
            INSERT INTO "LedgerAllocationTemplateLines" ("Id", "LedgerAllocationTemplateId", "BudgetId", "Sequence", "Type", "Amount", "Percent", "CreatedAt")
            VALUES (gen_random_uuid(), @oldTemplate, @home, 0, 2, NULL, NULL, now());
            """;
        foreach (var (name, value) in new (string, object)[]
        {
            ("user", UserId), ("email", $"{UserId}@email"), ("ledger", LedgerId), ("home", HomeId), ("travel", TravelId),
            ("food", FoodId), ("rent", RentId), ("flights", FlightsId), ("salary", SalaryId), ("bonus", BonusId),
            ("rentLine", RentLineId), ("foodLine", FoodLineId), ("restLine", RestLineId), ("oldTemplate", OldLedgerTemplateId)
        })
        {
            command.Parameters.AddWithValue(name, value);
        }
        await command.ExecuteNonQueryAsync();

        return connectionString;
    }

    private static async Task<List<object[]>> QueryAsync(string connectionString, string sql, params (string Name, object Value)[] parameters)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        var rows = new List<object[]>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var row = new object[reader.FieldCount];
            for (var i = 0; i < row.Length; i++)
            {
                row[i] = reader.IsDBNull(i) ? null! : reader.GetValue(i);
            }
            rows.Add(row);
        }

        return rows;
    }
}
