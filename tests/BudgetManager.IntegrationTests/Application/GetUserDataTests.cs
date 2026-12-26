using System.Text.Json;
using System.Text.Json.Nodes;
using BudgetManager.Application.Commands;
using BudgetManager.Application.Models;
using BudgetManager.Application.Queries;
using BudgetManager.Domain;
using BudgetManager.Domain.Models;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class GetUserDataTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private static readonly DateTimeOffset Date = new(2026, 5, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task GetUserData_WhenUserHasNoLedgers_ShouldReturnPreferencesOnly()
    {
        // Arrange
        await MockAuthenticatedUserAsync();

        // Act
        var result = await Mediator.Send(new GetUserDataQuery());

        // Assert
        result.ShouldSatisfyAllConditions(
            x => x.FormatVersion.ShouldBe(Constants.UserDataFormatVersion),
            x => x.User.Name.ShouldBe("Test User"),
            x => x.Data.Ledgers.ShouldBeEmpty(),
            x => x.Data.Preferences.Theme.ShouldBe("system"),
            x => x.Data.Preferences.FavoriteCurrencies.ShouldBe(["EUR", "USD", "PLN"]),
            x => x.Data.Preferences.Dashboard.Columns.Count.ShouldBe(2));
    }

    [Fact]
    public async Task GetUserData_WhenOtherUsersHaveData_ShouldNotContainIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        await SeedLedgerAsync();
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();

        // Act
        var result = await Mediator.Send(new GetUserDataQuery());

        // Assert
        result.Data.Ledgers.Select(x => x.Name).ShouldBe([ledger.Name]);
    }

    [Fact]
    public async Task GetUserData_WhenTransactionsAreInTransfer_ShouldListThemOnlyAsTransfer()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();
        var source = ledger.Accounts.Single().Id;
        var target = await SeedAccountAsync(ledger.Id);
        await Mediator.Send(new CreateAccountTransferCommand(source, target, new(25, "EUR"), Date, "Cash"));
        var targetName = (await Mediator.Send(new GetLedgerQuery(ledger.Id))).Accounts.Single(x => x.Id == target).Name;

        // Act
        var result = await Mediator.Send(new GetUserDataQuery());

        // Assert
        var data = result.Data.Ledgers.Single();
        data.ShouldSatisfyAllConditions(
            x => x.Transfers.Select(t => (From: x.Accounts[t.From - 1].Name, To: x.Accounts[t.To - 1].Name, t.Amount, t.Title)).ShouldBe([("Cash", targetName, 25m, "Cash")]),
            x => x.Exchanges.ShouldBeEmpty(),
            x => x.Accounts.ShouldAllBe(a => a.Incomes.Count == 0 && a.Expenses.Count == 0));
    }

    [Fact]
    public async Task GetUserData_WhenSerialized_ShouldHaveTheFieldsOfVersionOne()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        await SeedFullLedgerAsync();

        // Act
        var file = await Mediator.Send(new GetUserDataQuery());

        // Assert
        var json = JsonNode.Parse(JsonSerializer.Serialize(file, UserDataFileDTO.JsonOptions))!;
        var ledger = json["data"]!["ledgers"]![0]!;
        var account = ledger["accounts"]!.AsArray().Single(x => x!["name"]!.GetValue<string>() == "Cash")!;
        var income = account["incomes"]![0]!;
        var allocation = ledger["allocations"]![0]!;
        json.ShouldSatisfyAllConditions(
            x => FieldsOf(x).ShouldBe(["formatVersion", "exportedAt", "user", "data"]),
            x => FieldsOf(x["user"]).ShouldBe(["name", "email"]),
            x => FieldsOf(x["data"]).ShouldBe(["preferences", "ledgers"]),
            x => FieldsOf(x["data"]!["preferences"]).ShouldBe(["theme", "dateFormat", "defaultCurrency", "favoriteCurrencies", "language", "dashboard"]),
            x => FieldsOf(x["data"]!["preferences"]!["dashboard"]).ShouldBe(["columns"]),
            x => FieldsOf(x["data"]!["preferences"]!["dashboard"]!["columns"]![0]).ShouldBe(["width", "panels"]),
            x => FieldsOf(x["data"]!["preferences"]!["dashboard"]!["columns"]![0]!["panels"]![0]).ShouldBe(["name", "height"]),
            x => FieldsOf(ledger).ShouldBe(["name", "accounts", "budgets", "transfers", "exchanges", "initialAllocations", "allocations", "allocationTemplates"]),
            x => FieldsOf(account).ShouldBe(["id", "name", "archived", "initialBalance", "incomes", "expenses"]),
            x => FieldsOf(account["initialBalance"]).ShouldBe(["amount", "currency", "title", "createdAt"]),
            x => FieldsOf(income).ShouldBe(["amount", "currency", "date", "title", "createdAt", "allocation"]),
            x => FieldsOf(income["allocation"]).ShouldBe(["steps", "amounts"]),
            x => FieldsOf(income["allocation"]!["steps"]![0]).ShouldBe(["fund", "type", "value"]),
            x => FieldsOf(income["allocation"]!["amounts"]![0]).ShouldBe(["fund", "amount"]),
            x => FieldsOf(account["expenses"]![0]).ShouldBe(["amount", "currency", "date", "title", "createdAt", "fund"]),
            x => FieldsOf(ledger["budgets"]![0]).ShouldBe(["name", "funds"]),
            x => FieldsOf(ledger["budgets"]![0]!["funds"]![0]).ShouldBe(["id", "name", "archived"]),
            x => FieldsOf(ledger["transfers"]![0]).ShouldBe(["from", "to", "amount", "currency", "date", "title", "createdAt"]),
            x => FieldsOf(ledger["exchanges"]![0]).ShouldBe(["from", "to", "sold", "bought", "date", "title", "createdAt"]),
            x => FieldsOf(ledger["exchanges"]![0]!["sold"]).ShouldBe(["amount", "currency"]),
            x => FieldsOf(ledger["initialAllocations"]![0]).ShouldBe(["currency", "title", "createdAt", "steps", "amounts"]),
            x => FieldsOf(allocation).ShouldBe(["date", "currency", "title", "createdAt", "steps", "amounts"]),
            x => FieldsOf(ledger["allocationTemplates"]![0]).ShouldBe(["name", "steps"]),
            x => income["allocation"]!["steps"]![1]!["type"]!.GetValue<string>().ShouldBe("remainder"),
            x => income["allocation"]!["steps"]![1]!["value"].ShouldBeNull());
    }

    private async Task SeedFullLedgerAsync()
    {
        var (ledger, _) = await SeedLedgerWithInitialAllocationAsync();
        var cash = ledger.Accounts.Single().Id;
        var euros = await SeedAccountAsync(ledger.Id);
        var dollars = await Mediator.Send(new CreateAccountCommand(ledger.Id, new Money(0, "USD"), "Dollars"));
        var food = FundId(ledger, "Food");
        var rent = FundId(ledger, "Rent");

        await SeedIncomeAsync(cash, Date, new FundAmount(food, 20), new FundAmount(rent, 30));
        await SeedExpenseAsync(cash, food, 5, Date);
        await Mediator.Send(new CreateAccountTransferCommand(cash, euros, new(10, "EUR"), Date, "Cash"));
        await Mediator.Send(new CreateCurrencyExchangeCommand(cash, dollars, new(11, "USD"), new(10, "EUR"), Date, null));
        await SeedAllocationAsync(ledger.Id, "EUR", Date, new FundAmount(food, -10), new FundAmount(rent, 10));
        await SeedTemplateAsync(ledger.Id, "Salary", StepsOf(new FundAmount(rent, 9), new FundAmount(food, 1)));
    }

    private static string[] FieldsOf(JsonNode? node) => [.. node!.AsObject().Select(x => x.Key)];
}
