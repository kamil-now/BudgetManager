using System.Text.Json;
using System.Text.Json.Nodes;
using BudgetManager.Application.Commands;
using BudgetManager.Application.Models;
using BudgetManager.Application.Queries;
using BudgetManager.Domain.Models;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class GetUserDataTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private static readonly DateTimeOffset Date = new(2026, 5, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task GetUserData_WhenUserHasNoBudgets_ShouldReturnPreferencesOnly()
    {
        // Arrange
        await MockAuthenticatedUserAsync();

        // Act
        var result = await Mediator.Send(new GetUserDataQuery());

        // Assert
        result.ShouldSatisfyAllConditions(
            x => x.FormatVersion.ShouldBe(1),
            x => x.User.Name.ShouldBe("Test User"),
            x => x.Data.Budgets.ShouldBeEmpty(),
            x => x.Data.Preferences.Theme.ShouldBe("system"),
            x => x.Data.Preferences.FavoriteCurrencies.ShouldBe(["EUR", "USD", "PLN"]),
            x => x.Data.Preferences.Dashboards.ShouldBeEmpty());
    }

    [Fact]
    public async Task GetUserData_WhenOtherUsersHaveData_ShouldNotContainIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        await SeedBudgetAsync();
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();

        // Act
        var result = await Mediator.Send(new GetUserDataQuery());

        // Assert
        result.Data.Budgets.Select(x => x.Name).ShouldBe([budget.Name]);
    }

    [Fact]
    public async Task GetUserData_WhenTransactionsAreInTransfer_ShouldListThemOnlyAsTransfer()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();
        var source = budget.Accounts.Single().Id;
        var target = await SeedAccountAsync(budget.Id);
        await Mediator.Send(new CreateAccountTransferCommand(source, target, new(25, "EUR"), Date, "Cash"));
        var targetName = (await Mediator.Send(new GetBudgetQuery(budget.Id))).Accounts.Single(x => x.Id == target).Name;

        // Act
        var result = await Mediator.Send(new GetUserDataQuery());

        // Assert
        var data = result.Data.Budgets.Single();
        data.ShouldSatisfyAllConditions(
            x => x.Transfers.Select(t => (From: x.Accounts[t.From - 1].Name, To: x.Accounts[t.To - 1].Name, t.Amount, t.Title)).ShouldBe([("Cash", targetName, 25m, "Cash")]),
            x => x.Exchanges.ShouldBeEmpty(),
            x => x.Accounts.ShouldAllBe(a => a.Incomes.Count == 0 && a.Expenses.Count == 0));
    }

    [Fact]
    public async Task GetUserData_WhenAccountHasInitialBalancesInTwoCurrencies_ShouldExportBoth()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();
        await SeedInitialBalanceAsync(budget.Accounts.Single().Id, new Money(50, "USD"));

        // Act
        var result = await Mediator.Send(new GetUserDataQuery());

        // Assert
        var balances = result.Data.Budgets.Single().Accounts.Single().InitialBalances;
        balances.Select(x => (x.Amount, x.Currency)).ShouldBe([(0m, "EUR"), (50m, "USD")], ignoreOrder: true);
    }

    [Fact]
    public async Task GetUserData_WhenSerialized_ShouldHaveTheFieldsOfVersionOne()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        await SeedFullBudgetAsync();
        var budgetId = (await Mediator.Send(new GetBudgetsQuery())).Single().Id;
        await Mediator.Send(new UpdateDashboardCommand(budgetId, UserPreferencesTestData.ThreeColumns));

        // Act
        var file = await Mediator.Send(new GetUserDataQuery());

        // Assert
        var json = JsonNode.Parse(JsonSerializer.Serialize(file, UserDataFileDTO.JsonOptions))!;
        var budget = json["data"]!["budgets"]![0]!;
        var account = budget["accounts"]!.AsArray().Single(x => x!["name"]!.GetValue<string>() == "Cash")!;
        var income = account["incomes"]![0]!;
        var allocation = budget["allocations"]![0]!;
        json.ShouldSatisfyAllConditions(
            x => FieldsOf(x).ShouldBe(["formatVersion", "exportedAt", "user", "data"]),
            x => FieldsOf(x["user"]).ShouldBe(["name", "email"]),
            x => FieldsOf(x["data"]).ShouldBe(["preferences", "budgets"]),
            x => FieldsOf(x["data"]!["preferences"]).ShouldBe(["theme", "dateFormat", "defaultCurrency", "favoriteCurrencies", "language", "dashboards"]),
            x => FieldsOf(x["data"]!["preferences"]!["dashboards"]![0]).ShouldBe(["budget", "columns"]),
            x => FieldsOf(x["data"]!["preferences"]!["dashboards"]![0]!["columns"]![0]).ShouldBe(["width", "panels"]),
            x => FieldsOf(x["data"]!["preferences"]!["dashboards"]![0]!["columns"]![0]!["panels"]![0]).ShouldBe(["name", "height", "account"]),
            x => FieldsOf(budget).ShouldBe(["id", "successor", "name", "accounts", "funds", "transfers", "exchanges", "initialAllocations", "allocations", "allocationTemplates", "positions"]),
            x => FieldsOf(account).ShouldBe(["id", "name", "archived", "initialBalances", "incomes", "expenses", "investmentAccount"]),
            x => FieldsOf(account["initialBalances"]![0]).ShouldBe(["amount", "currency", "title", "createdAt"]),
            x => FieldsOf(income).ShouldBe(["amount", "currency", "date", "title", "createdAt", "allocation", "position"]),
            x => FieldsOf(income["allocation"]).ShouldBe(["steps", "amounts"]),
            x => FieldsOf(income["allocation"]!["steps"]![0]).ShouldBe(["fund", "type", "value"]),
            x => FieldsOf(income["allocation"]!["amounts"]![0]).ShouldBe(["fund", "amount"]),
            x => FieldsOf(account["expenses"]![0]).ShouldBe(["amount", "currency", "date", "title", "createdAt", "fund"]),
            x => FieldsOf(budget["positions"]![0]).ShouldBe(["id", "account", "fund", "name", "openedOn", "openingValue", "currency", "value", "valueDate", "closed", "taxPercent", "createdAt", "resultCreatedAt", "earlierPayouts"]),
            x => FieldsOf(budget["positions"]![0]!["earlierPayouts"]![0]).ShouldBe(["date", "amount"]),
            x => FieldsOf(budget["funds"]![0]).ShouldBe(["id", "name", "archived"]),
            x => FieldsOf(budget["transfers"]![0]).ShouldBe(["from", "to", "amount", "currency", "date", "title", "createdAt"]),
            x => FieldsOf(budget["exchanges"]![0]).ShouldBe(["from", "to", "sold", "bought", "date", "title", "createdAt"]),
            x => FieldsOf(budget["exchanges"]![0]!["sold"]).ShouldBe(["amount", "currency"]),
            x => FieldsOf(budget["initialAllocations"]![0]).ShouldBe(["currency", "title", "createdAt", "steps", "amounts"]),
            x => FieldsOf(allocation).ShouldBe(["date", "currency", "title", "createdAt", "steps", "amounts"]),
            x => FieldsOf(budget["allocationTemplates"]![0]).ShouldBe(["name", "steps"]),
            x => income["allocation"]!["steps"]![1]!["type"]!.GetValue<string>().ShouldBe("remainder"),
            x => income["allocation"]!["steps"]![1]!["value"].ShouldBeNull());
    }

    [Fact]
    public async Task GetUserData_WhenBudgetIsClosed_ShouldReferenceItsSuccessor()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        await SeedClosedBudgetAsync();

        // Act
        var result = await Mediator.Send(new GetUserDataQuery());

        // Assert
        var successor = result.Data.Budgets.Single(x => x.Name == "Successor");
        var closed = result.Data.Budgets.Single(x => x.Name != "Successor");
        closed.Successor.ShouldBe(successor.Id);
        successor.Successor.ShouldBeNull();
    }

    private async Task SeedFullBudgetAsync()
    {
        var (budget, _) = await SeedBudgetWithInitialAllocationAsync();
        var cash = budget.Accounts.Single().Id;
        var euros = await SeedAccountAsync(budget.Id);
        var dollars = await Mediator.Send(new CreateAccountCommand(budget.Id, new Money(0, "USD"), "Dollars"));
        var food = FundId(budget, "Food");
        var rent = FundId(budget, "Rent");

        await SeedIncomeAsync(cash, Date, new FundAmount(food, 20), new FundAmount(rent, 30));
        await Mediator.Send(new CreatePositionCommand(cash, food, "Bond", PositionDate, new(10, "EUR"), [new(PositionDate, 1)]));
        await SeedExpenseAsync(cash, food, 5, Date);
        await Mediator.Send(new CreateAccountTransferCommand(cash, euros, new(10, "EUR"), Date, "Cash"));
        await Mediator.Send(new CreateCurrencyExchangeCommand(cash, dollars, new(11, "USD"), new(10, "EUR"), Date, null));
        await SeedAllocationAsync(budget.Id, "EUR", Date, new FundAmount(food, -10), new FundAmount(rent, 10));
        await SeedTemplateAsync(budget.Id, "Salary", StepsOf(new FundAmount(rent, 9), new FundAmount(food, 1)));
    }

    private static string[] FieldsOf(JsonNode? node) => [.. node!.AsObject().Select(x => x.Key)];
}
