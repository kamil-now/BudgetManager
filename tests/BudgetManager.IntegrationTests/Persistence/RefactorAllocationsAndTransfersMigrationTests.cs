using Shouldly;
using static BudgetManager.IntegrationTests.TestDatabase;

namespace BudgetManager.IntegrationTests.Persistence;

public class RefactorAllocationsAndTransfersMigrationTests
{
    private const string PreviousMigration = "20261215113431_AddBudgetSequence";

    private static readonly DateTimeOffset SalaryDate = new(2026, 3, 5, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset SalaryCreatedAt = new(2026, 3, 6, 11, 30, 0, TimeSpan.Zero);

    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly Guid LedgerId = Guid.NewGuid();
    private static readonly Guid CashId = Guid.NewGuid();
    private static readonly Guid BankId = Guid.NewGuid();
    private static readonly Guid HomeId = Guid.NewGuid();
    private static readonly Guid FoodId = Guid.NewGuid();
    private static readonly Guid RentId = Guid.NewGuid();
    private static readonly Guid SalaryTransactionId = Guid.NewGuid();
    private static readonly Guid LunchTransactionId = Guid.NewGuid();
    private static readonly Guid InitialTransactionId = Guid.NewGuid();
    private static readonly Guid TransferExpenseId = Guid.NewGuid();
    private static readonly Guid TransferIncomeId = Guid.NewGuid();
    private static readonly Guid TopUpId = Guid.NewGuid();
    private static readonly Guid SalaryFoodId = Guid.NewGuid();
    private static readonly Guid SalaryRentId = Guid.NewGuid();
    private static readonly Guid LunchPaymentId = Guid.NewGuid();
    private static readonly Guid TopUpRentId = Guid.NewGuid();

    [Fact]
    public async Task Up_WhenExpenseWasPaidFromFund_ShouldSetItsFundAndDeleteThePaymentRow()
    {
        // Arrange
        var connectionString = await SeedAtPreviousMigrationAsync();

        // Act
        await MigrateAsync(connectionString);

        // Assert
        var expense = await QueryAsync(connectionString, """SELECT "FundId" FROM "AccountTransactions" WHERE "Id" = @id""", ("id", LunchTransactionId));
        expense.ShouldHaveSingleItem()[0].ShouldBe(FoodId);
        var payment = await QueryAsync(connectionString, """SELECT 1 FROM "FundTransactions" WHERE "Id" = @id""", ("id", LunchPaymentId));
        payment.ShouldBeEmpty();
    }

    [Fact]
    public async Task Up_WhenIncomeWasAllocated_ShouldCreateAnAllocationOfTheIncome()
    {
        // Arrange
        var connectionString = await SeedAtPreviousMigrationAsync();

        // Act
        await MigrateAsync(connectionString);

        // Assert
        var allocation = await QueryAsync(
            connectionString,
            """SELECT "LedgerId", "Currency", "IsInitial", "Title", "Date", "CreatedAt" FROM "Allocations" WHERE "IncomeId" = @income""",
            ("income", SalaryTransactionId));
        var row = allocation.ShouldHaveSingleItem();
        ((Guid)row[0], (string)row[1], (bool)row[2], row[3], new DateTimeOffset((DateTime)row[4]), new DateTimeOffset((DateTime)row[5]))
            .ShouldBe((LedgerId, "EUR", false, null, SalaryDate, SalaryCreatedAt));
        var withoutAllocation = await QueryAsync(connectionString, """SELECT 1 FROM "Allocations" WHERE "IncomeId" = @income""", ("income", LunchTransactionId));
        withoutAllocation.ShouldBeEmpty();
    }

    [Fact]
    public async Task Up_WhenIncomeWasAllocated_ShouldMoveItsRowsToTheNewAllocation()
    {
        // Arrange
        var connectionString = await SeedAtPreviousMigrationAsync();

        // Act
        await MigrateAsync(connectionString);

        // Assert
        var rows = await QueryAsync(
            connectionString,
            """
            SELECT f."Id" FROM "FundTransactions" AS f
            JOIN "Allocations" AS a ON a."Id" = f."AllocationId"
            WHERE a."IncomeId" = @income
            """,
            ("income", SalaryTransactionId));
        rows.Select(x => (Guid)x[0]).ShouldBe([SalaryFoodId, SalaryRentId], ignoreOrder: true);
    }

    [Fact]
    public async Task Up_WhenAllocationsHaveRows_ShouldCreateAFixedStepPerRowInCreationOrder()
    {
        // Arrange
        var connectionString = await SeedAtPreviousMigrationAsync();

        // Act
        await MigrateAsync(connectionString);

        // Assert
        var salarySteps = await QueryAsync(
            connectionString,
            """
            SELECT s."FundId", s."Sequence", s."Type", s."Value" FROM "AllocationSteps" AS s
            JOIN "Allocations" AS a ON a."Id" = s."AllocationId"
            WHERE a."IncomeId" = @income ORDER BY s."Sequence"
            """,
            ("income", SalaryTransactionId));
        salarySteps.Select(x => ((Guid)x[0], (int)x[1], (int)x[2], (decimal?)x[3])).ShouldBe([
            (FoodId, 0, 0, (decimal?)60m),
            (RentId, 1, 0, (decimal?)40m)]);
        var topUpSteps = await QueryAsync(
            connectionString,
            """SELECT "FundId", "Sequence", "Type", "Value" FROM "AllocationSteps" WHERE "AllocationId" = @allocation""",
            ("allocation", TopUpId));
        topUpSteps.Select(x => ((Guid)x[0], (int)x[1], (int)x[2], (decimal?)x[3])).ShouldBe([(RentId, 0, 0, (decimal?)15m)]);
    }

    [Fact]
    public async Task Up_WhenTransactionWasInitialBalance_ShouldMarkItInitial()
    {
        // Arrange
        var connectionString = await SeedAtPreviousMigrationAsync();

        // Act
        await MigrateAsync(connectionString);

        // Assert
        var flags = await QueryAsync(connectionString, """SELECT "Id", "IsInitial" FROM "AccountTransactions" WHERE "Id" IN (@initial, @salary)""", ("initial", InitialTransactionId), ("salary", SalaryTransactionId));
        var byId = flags.ToDictionary(x => (Guid)x[0], x => (bool)x[1]);
        byId[InitialTransactionId].ShouldBeTrue();
        byId[SalaryTransactionId].ShouldBeFalse();
    }

    [Fact]
    public async Task Up_WhenTransactionIsTransferExpense_ShouldClearItsTitle()
    {
        // Arrange
        var connectionString = await SeedAtPreviousMigrationAsync();

        // Act
        await MigrateAsync(connectionString);

        // Assert
        var titles = await QueryAsync(connectionString, """SELECT "Id", "Title" FROM "AccountTransactions" WHERE "Id" IN (@expense, @income)""", ("expense", TransferExpenseId), ("income", TransferIncomeId));
        var byId = titles.ToDictionary(x => (Guid)x[0], x => (string?)x[1]);
        byId[TransferExpenseId].ShouldBeNull();
        byId[TransferIncomeId].ShouldBe("Transfer");
    }

    private static async Task<string> SeedAtPreviousMigrationAsync()
    {
        var connectionString = CreateMigratedDatabase(PreviousMigration);
        await ExecuteAsync(connectionString, """
            INSERT INTO "Users" ("Id", "Email", "HashedPassword", "Theme", "DateFormat", "DefaultCurrency", "FavoriteCurrencies", "Language", "Dashboard", "CreatedAt")
            VALUES (@user, @email, 'hash', 'system', 'default', 'EUR', 'EUR', 'en', '{"Columns":[]}', now());
            INSERT INTO "Ledgers" ("Id", "OwnerId", "Name", "CreatedAt") VALUES (@ledger, @user, 'Ledger', now());
            INSERT INTO "Accounts" ("Id", "LedgerId", "Name", "IsArchived", "Sequence", "CreatedAt")
            VALUES (@cash, @ledger, 'Cash', false, 0, now()), (@bank, @ledger, 'Bank', false, 1, now());
            INSERT INTO "Budgets" ("Id", "LedgerId", "Name", "Sequence", "CreatedAt") VALUES (@home, @ledger, 'Home', 0, now());
            INSERT INTO "Funds" ("Id", "BudgetId", "Name", "IsArchived", "Sequence", "CreatedAt")
            VALUES (@food, @home, 'Food', false, 0, now()), (@rent, @home, 'Rent', false, 1, now());
            INSERT INTO "AccountTransactions" ("Id", "AccountId", "Amount", "Currency", "Date", "Title", "Type", "CreatedAt")
            VALUES (@salary, @cash, 100, 'EUR', @salaryDate, 'Salary', 0, @salaryCreated),
                   (@lunch, @cash, -20, 'EUR', now(), 'Lunch', 0, now()),
                   (@initial, @cash, 50, 'EUR', '0001-01-01Z', NULL, 1, now()),
                   (@transferExpense, @cash, -10, 'EUR', now(), 'Transfer', 2, now()),
                   (@transferIncome, @bank, 10, 'EUR', now(), 'Transfer', 3, now());
            INSERT INTO "AccountTransfers" ("Id", "IncomeId", "ExpenseId", "CreatedAt") VALUES (gen_random_uuid(), @transferIncome, @transferExpense, now());
            INSERT INTO "Allocations" ("Id", "LedgerId", "Currency", "Date", "Title", "IsInitial", "CreatedAt") VALUES (@topUp, @ledger, 'EUR', now(), 'Top-up', false, now());
            INSERT INTO "FundTransactions" ("Id", "FundId", "Amount", "Currency", "Date", "Title", "AccountTransactionId", "AllocationId", "CreatedAt")
            VALUES (@salaryFood, @food, 60, 'EUR', now(), 'Salary', @salary, NULL, now()),
                   (@salaryRent, @rent, 40, 'EUR', now(), 'Salary', @salary, NULL, now() + interval '1 second'),
                   (@lunchPayment, @food, -20, 'EUR', now(), 'Lunch', @lunch, NULL, now()),
                   (@topUpRent, @rent, 15, 'EUR', now(), NULL, NULL, @topUp, now());
            """,
            ("user", UserId), ("email", $"{UserId}@email"), ("ledger", LedgerId), ("cash", CashId), ("bank", BankId),
            ("home", HomeId), ("food", FoodId), ("rent", RentId), ("salary", SalaryTransactionId), ("lunch", LunchTransactionId),
            ("initial", InitialTransactionId), ("transferExpense", TransferExpenseId), ("transferIncome", TransferIncomeId),
            ("topUp", TopUpId), ("salaryFood", SalaryFoodId), ("salaryRent", SalaryRentId), ("lunchPayment", LunchPaymentId),
            ("topUpRent", TopUpRentId), ("salaryDate", SalaryDate), ("salaryCreated", SalaryCreatedAt));

        return connectionString;
    }
}
