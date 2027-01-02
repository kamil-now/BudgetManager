using System.Text.Json;
using System.Text.Json.Nodes;
using BudgetManager.Application.Commands;
using BudgetManager.Application.Models;
using BudgetManager.Application.Queries;
using BudgetManager.Application.Validators;
using BudgetManager.Domain.Enums;
using BudgetManager.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit.Abstractions;
using static BudgetManager.Application.Models.UserDataDTO;

namespace BudgetManager.IntegrationTests.Application;

public class ImportUserDataTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private static readonly DateTimeOffset Date = new(2026, 5, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly Dictionary<Guid, DashboardLayout> NoDashboards = [];

    [Fact]
    public async Task ImportUserData_WhenFileIsExported_ShouldRestoreEverything()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        await SeedEverythingAsync();
        var exported = await Mediator.Send(new GetUserDataQuery());
        var budgetsOfA = await Mediator.Send(new GetBudgetsQuery());
        var resultsOfA = await QueryAllAsync(budgetsOfA.Single().Id);
        await MockAuthenticatedUserAsync();

        // Act
        await Mediator.Send(ImportCommandOf(exported));

        // Assert
        var budgetsOfB = await Mediator.Send(new GetBudgetsQuery());
        var resultsOfB = await QueryAllAsync(budgetsOfB.Single().Id);
        var reexported = await Mediator.Send(new GetUserDataQuery());
        resultsOfB.ShouldSatisfyAllConditions(
            x => WithoutIds(x.Budget).ShouldBe(WithoutIds(resultsOfA.Budget)),
            x => WithoutIds(x.Feed).ShouldBe(WithoutIds(resultsOfA.Feed)),
            x => WithoutIds(x.Statistics).ShouldBe(WithoutIds(resultsOfA.Statistics)),
            x => WithoutIds(x.Templates).ShouldBe(WithoutIds(resultsOfA.Templates)),
            x => WithoutIds(x.Preferences with { Dashboards = NoDashboards }).ShouldBe(WithoutIds(resultsOfA.Preferences with { Dashboards = NoDashboards })));
        Normalized(reexported.Data).ShouldBe(Normalized(exported.Data));
    }

    [Fact]
    public async Task ImportUserData_WhenUserIsDemoUser_ShouldThrowAuthorizationException()
    {
        // Arrange
        await StartDemoAsync();
        var command = new ImportUserDataCommand(1, JsonDocument.Parse("{}").RootElement);

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() => Mediator.Send(command));
    }

    [Fact]
    public async Task ImportUserData_WhenAllocationHasOnlyFixedSteps_ShouldRestoreIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();
        var incomeId = await SeedIncomeAsync(budget.Accounts.Single().Id, Date, new FundAmount(FundId(budget, "Food"), 30), new FundAmount(FundId(budget, "Rent"), 20));
        await DbContext.AllocationSteps
            .Where(x => x.Allocation.IncomeId == incomeId && x.Type == AllocationStepType.Remainder)
            .ExecuteUpdateAsync(x => x.SetProperty(s => s.Type, AllocationStepType.Fixed).SetProperty(s => s.Value, 20m));

        // Act
        var (exported, imported) = await ImportAsNewUserAsync();

        // Assert
        imported.Budgets.Single().Accounts.Single().Incomes.Single().Allocation!.Steps.Select(x => x.Type).ShouldBe([StepType.Fixed, StepType.Fixed]);
        Normalized(imported).ShouldBe(Normalized(exported));
    }

    [Fact]
    public async Task ImportUserData_WhenAllocationHasOnlyPercentSteps_ShouldRestoreIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();
        var rent = FundId(budget, "Rent");
        var incomeId = await Mediator.Send(new CreateIncomeCommand(
            new(100, "EUR"),
            budget.Accounts.Single().Id,
            [new(FundId(budget, "Food"), 0, AllocationStepType.Percent, 40), new(rent, 1, AllocationStepType.Remainder)],
            Date,
            "Income"));
        await DbContext.AllocationSteps.Where(x => x.Allocation.IncomeId == incomeId && x.FundId == rent).ExecuteDeleteAsync();
        await DbContext.FundTransactions.Where(x => x.Allocation.IncomeId == incomeId && x.FundId == rent).ExecuteDeleteAsync();

        // Act
        var (exported, imported) = await ImportAsNewUserAsync();

        // Assert
        imported.Budgets.Single().Accounts.Single().Incomes.Single().Allocation!.Steps.Single().Type.ShouldBe(StepType.Percent);
        Normalized(imported).ShouldBe(Normalized(exported));
    }

    [Fact]
    public async Task ImportUserData_WhenBudgetHasInitialAllocation_ShouldRestoreIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        await SeedBudgetWithInitialAllocationAsync();

        // Act
        var (exported, imported) = await ImportAsNewUserAsync();

        // Assert
        imported.Budgets.Single().InitialAllocations.Count.ShouldBe(1);
        Normalized(imported).ShouldBe(Normalized(exported));
    }

    [Fact]
    public async Task ImportUserData_WhenIncomeIsMoreThanItsAllocation_ShouldRestoreIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();
        var cash = budget.Accounts.Single().Id;
        var incomeId = await SeedIncomeAsync(cash, Date, new FundAmount(FundId(budget, "Food"), 60), new FundAmount(FundId(budget, "Rent"), 40));
        await Mediator.Send(new UpdateIncomeCommand(incomeId, cash, new(150, "EUR"), Date, "Income", null));

        // Act
        var (exported, imported) = await ImportAsNewUserAsync();

        // Assert
        imported.Budgets.Single().Accounts.Single().Incomes.Single().ShouldSatisfyAllConditions(
            x => x.Amount.ShouldBe(150),
            x => x.Allocation!.Amounts.Sum(a => a.Amount).ShouldBe(100));
        Normalized(imported).ShouldBe(Normalized(exported));
    }

    [Fact]
    public async Task ImportUserData_WhenExpenseHasNoFund_ShouldRestoreIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();
        var expenseId = await SeedExpenseAsync(budget.Accounts.Single().Id, FundId(budget, "Food"), 10, Date);
        await DbContext.AccountTransactions.Where(x => x.Id == expenseId).ExecuteUpdateAsync(x => x.SetProperty(t => t.FundId, (Guid?)null));

        // Act
        var (exported, imported) = await ImportAsNewUserAsync();

        // Assert
        imported.Budgets.Single().Accounts.Single().Expenses.Single().Fund.ShouldBeNull();
        Normalized(imported).ShouldBe(Normalized(exported));
    }

    [Fact]
    public async Task ImportUserData_WhenAccountHasNoInitialBalance_ShouldRestoreIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();
        var cash = budget.Accounts.Single().Id;
        await DbContext.AccountTransactions.Where(x => x.AccountId == cash && x.IsInitial).ExecuteDeleteAsync();

        // Act
        var (exported, imported) = await ImportAsNewUserAsync();

        // Assert
        imported.Budgets.Single().Accounts.Single().InitialBalances.ShouldBeEmpty();
        Normalized(imported).ShouldBe(Normalized(exported));
    }

    [Fact]
    public async Task ImportUserData_WhenInitialBalanceIsZero_And_HasTitle_ShouldRestoreIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();
        var cash = budget.Accounts.Single().Id;
        await DbContext.AccountTransactions.Where(x => x.AccountId == cash && x.IsInitial).ExecuteUpdateAsync(x => x.SetProperty(t => t.Title, "Opening"));

        // Act
        var (exported, imported) = await ImportAsNewUserAsync();

        // Assert
        imported.Budgets.Single().Accounts.Single().InitialBalances.Single().ShouldSatisfyAllConditions(
            x => x.Amount.ShouldBe(0),
            x => x.Title.ShouldBe("Opening"));
        Normalized(imported).ShouldBe(Normalized(exported));
    }

    [Fact]
    public async Task ImportUserData_WhenAccountHasInitialBalancesInTwoCurrencies_ShouldRestoreBoth()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();
        await SeedInitialBalanceAsync(budget.Accounts.Single().Id, new Money(50, "USD"));

        // Act
        var (exported, imported) = await ImportAsNewUserAsync();

        // Assert
        var balances = imported.Budgets.Single().Accounts.Single().InitialBalances;
        balances.Select(x => (x.Amount, x.Currency)).ShouldBe([(0m, "EUR"), (50m, "USD")], ignoreOrder: true);
        Normalized(imported).ShouldBe(Normalized(exported));
    }

    [Fact]
    public async Task ImportUserData_WhenArchivedAccountsShareName_ShouldRestoreThem()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();
        await SeedArchivedAccountAsync(budget.Id, "Twin");
        await SeedArchivedAccountAsync(budget.Id, "Twin");

        // Act
        var (exported, imported) = await ImportAsNewUserAsync();

        // Assert
        imported.Budgets.Single().Accounts.Where(x => x.Archived).Select(x => x.Name).ShouldBe(["Twin", "Twin"]);
        Normalized(imported).ShouldBe(Normalized(exported));
    }

    [Fact]
    public async Task ImportUserData_WhenArchivedFundHasExpense_ShouldRestoreIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();
        await SeedExpenseAsync(budget.Accounts.Single().Id, FundId(budget, "Food"), 10, Date);
        await ArchiveFundAsync(budget, "Food");

        // Act
        var (exported, imported) = await ImportAsNewUserAsync();

        // Assert
        var importedBudget = imported.Budgets.Single();
        var archivedFund = importedBudget.Funds.Single(x => x.Archived);
        importedBudget.Accounts.Single().Expenses.Single().Fund.ShouldBe(archivedFund.Id);
        Normalized(imported).ShouldBe(Normalized(exported));
    }

    [Fact]
    public async Task ImportUserData_WhenBudgetHasNoFunds_ShouldRestoreIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();
        await DbContext.Funds.Where(x => x.BudgetId == budget.Id).ExecuteDeleteAsync();

        // Act
        var (exported, imported) = await ImportAsNewUserAsync();

        // Assert
        imported.Budgets.Single().Funds.ShouldBeEmpty();
        Normalized(imported).ShouldBe(Normalized(exported));
    }

    [Fact]
    public async Task ImportUserData_WhenTemplatePercentsExceedWhole_ShouldRestoreIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();
        var food = FundId(budget, "Food");
        var templateId = await SeedTemplateAsync(
            budget.Id,
            "Salary",
            new AllocationStepDTO(food, 0, AllocationStepType.Percent, 50),
            new AllocationStepDTO(FundId(budget, "Rent"), 1, AllocationStepType.Percent, 40),
            new AllocationStepDTO(food, 2, AllocationStepType.Remainder));
        await DbContext.AllocationTemplateSteps.Where(x => x.AllocationTemplateId == templateId && x.Sequence == 1).ExecuteUpdateAsync(x => x.SetProperty(s => s.Value, 60m));

        // Act
        var (exported, imported) = await ImportAsNewUserAsync();

        // Assert
        imported.Budgets.Single().AllocationTemplates.Single().Steps.Select(x => x.Value).ShouldBe([50, 60, null]);
        Normalized(imported).ShouldBe(Normalized(exported));
    }

    [Fact]
    public async Task ImportUserData_WhenIncomesShareDate_ShouldKeepTheirOrder()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();
        var cash = budget.Accounts.Single().Id;
        var food = FundId(budget, "Food");
        await SeedIncomeAsync(cash, Date, new FundAmount(food, 1));
        await SeedIncomeAsync(cash, Date, new FundAmount(food, 2));

        // Act
        var (exported, imported) = await ImportAsNewUserAsync();

        // Assert
        imported.Budgets.Single().Accounts.Single().Incomes.Select(x => x.Amount).ShouldBe([1, 2]);
        Normalized(imported).ShouldBe(Normalized(exported));
    }

    [Fact]
    public async Task ImportUserData_WhenFileIsVersionOne_ShouldImportIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();

        // Act
        await Mediator.Send(UserDataTestData.Command());

        // Assert
        var exported = await Mediator.Send(new GetUserDataQuery());
        var file = JsonNode.Parse(UserDataTestData.VersionOne)!["data"].Deserialize<UserDataDTO>(UserDataFileDTO.JsonOptions)!;
        var expected = file with { Budgets = [.. file.Budgets.Select(x => x with { Positions = [] })] };
        Normalized(exported.Data).ShouldBe(Normalized(expected));
    }

    [Fact]
    public async Task ImportUserData_WhenBudgetHasPositions_ShouldRestoreThem()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (budget, openId) = await SeedBudgetWithPositionAsync();
        var cash = budget.Accounts.Single().Id;
        var food = FundId(budget, "Food");
        await SetCreatedAtOfInitialRowsAsync(budget.Id, cash, "EUR", Date);
        await Mediator.Send(new UpdateAccountCommand(cash, "Cash", IsInvestmentAccount: true));
        await Mediator.Send(new UpdatePositionCommand(openId, cash, food, "Bond", PositionDate, new(100, "EUR"), 110, 19, PositionDate, [new(PositionDate, 1)]));
        await SeedPayoutAsync(cash, openId);
        await ClosePositionAsync(await SeedPositionAsync(cash, food, 50, "Shares"), 60);
        await ClosePositionAsync(await SeedPositionAsync(cash, food, 20, "Coins"), 15);
        await Mediator.Send(new UpdateDashboardCommand(budget.Id, new([new(100, [new("accounts", 25), new("funds", 25), new("transactions", 25), new("investments", 25, cash)])])));
        var exported = await Mediator.Send(new GetUserDataQuery());
        var resultsOfA = await QueryAllAsync(budget.Id);
        await MockAuthenticatedUserAsync();

        // Act
        await Mediator.Send(ImportCommandOf(exported));

        // Assert
        var resultsOfB = await QueryAllAsync((await Mediator.Send(new GetBudgetsQuery())).Single().Id);
        var reexported = await Mediator.Send(new GetUserDataQuery());
        resultsOfB.ShouldSatisfyAllConditions(
            x => WithoutIds(x.Budget).ShouldBe(WithoutIds(resultsOfA.Budget)),
            x => WithoutIds(x.Feed).ShouldBe(WithoutIds(resultsOfA.Feed)));
        Normalized(reexported.Data).ShouldBe(Normalized(exported.Data));
    }

    [Fact]
    public async Task ImportUserData_WhenPositionsAreNotCovered_ShouldThrowValidationException_And_ChangeNothing()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (budget, _) = await SeedBudgetWithPositionAsync();
        var exported = await Mediator.Send(new GetUserDataQuery());
        var data = JsonSerializer.SerializeToNode(exported.Data, UserDataFileDTO.JsonOptions)!;
        data["budgets"]![0]!["positions"]![0]!["openingValue"] = 500;
        await MockAuthenticatedUserAsync();

        // Act & Assert
        var ex = await Should.ThrowAsync<ValidationException>(() => Mediator.Send(new ImportUserDataCommand(1, data.Deserialize<JsonElement>())));
        ex.Message.ShouldBe($"Budget {budget.Name}: Account Cash must keep at least 500.00 EUR for its open investments.");
        (await Mediator.Send(new GetBudgetsQuery())).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("accounts", "Account Cash")]
    [InlineData("funds", "Fund Food")]
    public async Task ImportUserData_WhenAnOpenPositionIsOnAnArchivedItem_ShouldThrowValidationException(string items, string item)
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        await SeedBudgetWithPositionAsync();
        var exported = await Mediator.Send(new GetUserDataQuery());
        var data = JsonSerializer.SerializeToNode(exported.Data, UserDataFileDTO.JsonOptions)!;
        data["budgets"]![0]![items]![0]!["archived"] = true;
        await MockAuthenticatedUserAsync();

        // Act & Assert
        var ex = await Should.ThrowAsync<ValidationException>(() => Mediator.Send(new ImportUserDataCommand(1, data.Deserialize<JsonElement>())));
        ex.Message.ShouldBe($"budgets[0]: {item} has open investments and cannot be archived.");
    }

    [Fact]
    public async Task ImportUserData_WhenAccountHasData_ShouldKeepItsBudgets_And_ReplacePreferences()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();
        await Mediator.Send(new UpdateUserPreferencesCommand("light", "yyyy-MM-dd", "PLN", ["PLN"], "pl"));

        // Act
        await Mediator.Send(UserDataTestData.Command());

        // Assert
        var budgets = await Mediator.Send(new GetBudgetsQuery());
        var preferences = await Mediator.Send(new GetUserPreferencesQuery());
        budgets.Select(x => x.Name).ShouldBe([budget.Name, "Home"], ignoreOrder: true);
        preferences.ShouldSatisfyAllConditions(
            x => x.Theme.ShouldBe("dark"),
            x => x.DateFormat.ShouldBe("dd.MM.yyyy"),
            x => x.DefaultCurrency.ShouldBe("EUR"),
            x => x.FavoriteCurrencies.ShouldBe(["EUR", "USD"]),
            x => x.Language.ShouldBe("en"));
    }

    [Fact]
    public async Task ImportUserData_WhenAccountHasBudgetWithLayout_ShouldKeepIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();
        await Mediator.Send(new UpdateDashboardCommand(budget.Id, UserPreferencesTestData.ThreeColumns));

        // Act
        await Mediator.Send(UserDataTestData.Command());

        // Assert
        var dashboards = (await Mediator.Send(new GetUserPreferencesQuery())).Dashboards;
        JsonSerializer.Serialize(dashboards[budget.Id]).ShouldBe(JsonSerializer.Serialize(UserPreferencesTestData.ThreeColumns));
    }

    [Fact]
    public async Task ImportUserData_WhenFileIsImportedTwice_ShouldAddBudgetsAgain()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        await Mediator.Send(UserDataTestData.Command());

        // Act
        await Mediator.Send(UserDataTestData.Command());

        // Assert
        (await Mediator.Send(new GetBudgetsQuery())).Select(x => x.Name).ShouldBe(["Home", "Home"]);
    }

    [Fact]
    public async Task ImportUserData_WhenLastBudgetIsInvalid_ShouldChangeNothing()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var command = UserDataTestData.Command(file =>
        {
            var budgets = file["data"]!["budgets"]!.AsArray();
            budgets.Add(budgets[0]!.DeepClone());
            budgets[1]!["id"] = 2;
            budgets[1]!["transfers"]![0]!["to"] = 1;
        });

        // Act & Assert
        await Should.ThrowAsync<ValidationException>(() => Mediator.Send(command));
        (await Mediator.Send(new GetBudgetsQuery())).ShouldBeEmpty();
        (await Mediator.Send(new GetUserPreferencesQuery())).Theme.ShouldBe("system");
    }

    [Fact]
    public async Task ImportUserData_WhenOtherUsersExist_ShouldNotChangeTheirData()
    {
        // Arrange
        var otherUser = await MockAuthenticatedUserAsync();
        await SeedEverythingAsync();
        var before = await Mediator.Send(new GetUserDataQuery());
        await MockAuthenticatedUserAsync();

        // Act
        await Mediator.Send(UserDataTestData.Command());

        // Assert
        MockCurrentUserService.MockUserId = otherUser.ToString();
        var after = await Mediator.Send(new GetUserDataQuery());
        Normalized(after.Data).ShouldBe(Normalized(before.Data));
    }

    [Fact]
    public async Task ImportUserData_WhenFileHasClosedBudget_ShouldLinkImportedBudgetToImportedSuccessor()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        await SeedClosedBudgetAsync();
        var exported = await Mediator.Send(new GetUserDataQuery());
        await MockAuthenticatedUserAsync();

        // Act
        await Mediator.Send(ImportCommandOf(exported));

        // Assert
        var budgets = (await Mediator.Send(new GetBudgetsQuery())).ToArray();
        var successor = budgets.Single(x => x.Name == "Successor");
        budgets.Single(x => x.Name != "Successor").SuccessorId.ShouldBe(successor.Id);
        successor.SuccessorId.ShouldBeNull();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public async Task ImportUserData_WhenFormatVersionIsNotSupported_ShouldThrowValidationException(int version)
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var command = UserDataTestData.Command(file =>
        {
            file["formatVersion"] = version;
            file["data"] = "content that no supported version can read";
        });

        // Act & Assert
        var ex = await Should.ThrowAsync<ValidationException>(() => Mediator.Send(command));
        ex.Message.ShouldBe($"File format version {version} is not supported.");
    }

    public sealed class UnreadableContent : TheoryData<string, string>
    {
        public UnreadableContent()
        {
            Add(UserDataTestData.Edit(file => file.AsObject().Remove("data")), "The file is not valid at $.");
            Add(UserDataTestData.Edit(file => file["data"] = null), "The file is not valid at $.");
            Add(UserDataTestData.Edit(file => file["data"]!["budgets"] = null), "The file is not valid at $.budgets.");
            Add(UserDataTestData.Edit(file => file["data"]!["budgets"]![0] = null), "The file is not valid at $.budgets[0].");
            Add(UserDataTestData.Edit(file => file["data"]!["budgets"]![0]!["accounts"]![0]!["incomes"]![0]!["allocation"]!["steps"]![0] = null), "The file is not valid at $.budgets[0].accounts[0].incomes[0].allocation.steps[0].");
            Add(UserDataTestData.Edit(file => file["data"]!["budgets"]![0]!.AsObject().Remove("name")), "The file is not valid at $.budgets[0].");
            Add(UserDataTestData.Edit(file => file["data"]!["budgets"]![0]!["unknown"] = 1), "The file is not valid at $.budgets[0].unknown.");
            Add(UserDataTestData.VersionOne.Replace("\"name\": \"Home\",", "\"name\": \"Home\", \"name\": \"Home\","), "The file is not valid at $.budgets[0].name.");
            Add(UserDataTestData.Edit(file => file["data"]!["budgets"]![0]!["accounts"]![0]!["incomes"]![0]!["amount"] = "3000"), "The file is not valid at $.budgets[0].accounts[0].incomes[0].amount.");
            Add(UserDataTestData.Edit(file => file["data"]!["budgets"]![0]!["accounts"]![0]!["incomes"]![0]!["allocation"]!["steps"]![0]!["type"] = "unknown"), "The file is not valid at $.budgets[0].accounts[0].incomes[0].allocation.steps[0].type.");
            Add(UserDataTestData.Edit(file => file["data"]!["budgets"]![0]!["Name"] = file["data"]!["budgets"]![0]!["name"]!.DeepClone()), "The file is not valid at $.budgets[0].Name.");
            Add(UserDataTestData.VersionOne.Replace("\"name\": \"Home\",", "\"name\": \"Home\", \"\\ud800\": [null],"), "The file is not valid at $.budgets[0].");
        }
    }

    [Theory]
    [ClassData(typeof(UnreadableContent))]
    public async Task ImportUserData_WhenContentIsNotReadable_ShouldThrowValidationException(string json, string expectedException)
    {
        // Arrange
        await MockAuthenticatedUserAsync();

        // Act & Assert
        var ex = await Should.ThrowAsync<ValidationException>(() => Mediator.Send(UserDataTestData.Command(json)));
        ex.Message.ShouldBe(expectedException);
    }

    public sealed class BrokenRules : TheoryData<string, string>
    {
        public BrokenRules()
        {
            Add(UserDataTestData.Edit(file => file["data"]!["budgets"]![0]!["accounts"]![3]!["archived"] = false), "budgets[0]: Account with name Wallet already exists in the budget.");
            Add(UserDataTestData.Edit(file => file["data"]!["budgets"]![0]!["allocationTemplates"]!.AsArray().Add(file["data"]!["budgets"]![0]!["allocationTemplates"]![0]!.DeepClone())), "budgets[0].allocationTemplates: Allocation template with name Salary already exists in the budget.");
            Add(UserDataTestData.Edit(file => file["data"]!["budgets"]![0]!["transfers"]![0]!["to"] = 1), "budgets[0].transfers[0]: Transfer target account must be different from the source account.");
            Add(UserDataTestData.Edit(file => file["data"]!["budgets"]![0]!["allocations"]![0]!["amounts"]!.AsArray().Add(new JsonObject { ["fund"] = 3, ["amount"] = 1 })), "budgets[0].allocations[0]: Every allocated amount needs a step of its fund.");
            Add(UserDataTestData.Edit(file => file["data"]!["budgets"]![0]!["accounts"]![0]!["incomes"]![0]!["allocation"]!["amounts"]![0]!["amount"] = 4000), "budgets[0].accounts[0].incomes[0].allocation: Allocated amounts cannot be more than the income.");
            Add(UserDataTestData.Edit(file => file["data"]!["budgets"]![0]!["allocations"]![0]!["amounts"]![0]!["amount"] = 0), "budgets[0].allocations[0]: Allocated amount cannot be zero.");
            Add(UserDataTestData.Edit(file => file["data"]!["budgets"]![0]!["exchanges"]![0]!["bought"]!["currency"] = "EUR"), "budgets[0].exchanges[0]: Buy and sell values cannot have the same currency.");
            Add(UserDataTestData.Edit(file => file["data"]!["preferences"]!["dashboards"]![0]!["columns"]![0]!["width"] = 50), "preferences.dashboards[0]: Dashboard column widths must each be at least 10 and add up to 100.");
            Add(UserDataTestData.Edit(file => file["data"]!["budgets"]![0]!["positions"] = new JsonArray(new JsonObject
            {
                ["id"] = 1,
                ["account"] = 1,
                ["fund"] = 1,
                ["name"] = "Bond",
                ["openedOn"] = "2026-01-01T00:00:00+00:00",
                ["openingValue"] = 100,
                ["currency"] = "EUR",
                ["value"] = null,
                ["valueDate"] = null,
                ["closed"] = false,
                ["taxPercent"] = null,
                ["createdAt"] = "2026-01-01T00:00:00+00:00",
                ["resultCreatedAt"] = null,
                ["earlierPayouts"] = new JsonArray([.. Enumerable.Range(0, 1001).Select(_ => new JsonObject { ["date"] = "2026-01-01T00:00:00+00:00", ["amount"] = 1 })])
            })), "budgets[0].positions[0] earlierPayouts value is too long. Max length is 1000.");
        }
    }

    [Theory]
    [ClassData(typeof(BrokenRules))]
    public async Task ImportUserData_WhenDomainRuleIsBroken_ShouldThrowValidationExceptionWithPath(string json, string expectedException)
    {
        // Arrange
        await MockAuthenticatedUserAsync();

        // Act & Assert
        var ex = await Should.ThrowAsync<ValidationException>(() => Mediator.Send(UserDataTestData.Command(json)));
        ex.Message.ShouldBe(expectedException);
    }

    [Fact]
    public async Task ImportUserData_WhenDateHasOffset_ShouldStoreTheSameMoment()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var command = UserDataTestData.Command(file => file["data"]!["budgets"]![0]!["accounts"]![0]!["incomes"]![0]!["date"] = "2026-11-02T10:00:00+02:00");

        // Act
        await Mediator.Send(command);

        // Assert
        var income = (await Mediator.Send(new GetUserDataQuery())).Data.Budgets.Single().Accounts[0].Incomes[0];
        income.Date.ShouldBe(new DateTimeOffset(2026, 11, 2, 8, 0, 0, TimeSpan.Zero));
    }

    private static ImportUserDataCommand ImportCommandOf(UserDataFileDTO file)
        => new(file.FormatVersion, JsonSerializer.SerializeToElement(file.Data, UserDataFileDTO.JsonOptions));

    /// <summary>
    /// The export without what a file does not hold: the order of fund rows inside one item and of initial allocations or initial balances that share a creation time.
    /// </summary>
    private static string Normalized(UserDataDTO data)
    {
        var node = JsonSerializer.SerializeToNode(data, UserDataFileDTO.JsonOptions)!;
        foreach (var budget in node["budgets"]!.AsArray())
        {
            SortBy(budget!["initialAllocations"]!.AsArray(), "currency");
            foreach (var account in budget["accounts"]!.AsArray())
            {
                SortBy(account!["initialBalances"]!.AsArray(), "currency");
            }
        }
        SortAmounts(node);
        return node.ToJsonString();
    }

    /// <summary>
    /// The result without database ids, which differ between users, and without the order of fund rows inside one feed item and of currencies inside one balance.
    /// </summary>
    private static string WithoutIds(object? result)
    {
        var node = JsonSerializer.SerializeToNode(result, JsonSerializerOptions.Web);
        RemoveIdsAndOrder(node);
        return node?.ToJsonString() ?? "null";
    }

    private static void RemoveIdsAndOrder(JsonNode? node)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (var (name, value) in obj.OrderBy(x => x.Key, StringComparer.Ordinal).ToArray())
                {
                    obj.Remove(name);
                    if (value is not JsonValue text || !text.TryGetValue<string>(out var s) || !Guid.TryParse(s, out _))
                    {
                        RemoveIdsAndOrder(value);
                        obj.Add(name, value);
                    }
                }
                if (obj["fundTransactions"] is JsonArray fundTransactions)
                {
                    SortBy(fundTransactions, "fundName");
                }
                break;

            case JsonArray array:
                foreach (var item in array)
                {
                    RemoveIdsAndOrder(item);
                }
                break;
        }
    }

    private static void SortAmounts(JsonNode node)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (var (name, value) in obj.ToArray())
                {
                    if (name == "amounts")
                    {
                        SortBy(value!.AsArray(), "fund");
                    }
                    SortAmounts(value!);
                }
                break;

            case JsonArray array:
                foreach (var item in array)
                {
                    SortAmounts(item!);
                }
                break;
        }
    }

    private static void SortBy(JsonArray array, string property)
    {
        var sorted = array.OrderBy(x => x![property]!.ToJsonString(), StringComparer.Ordinal).Select(x => x!.DeepClone()).ToArray();
        array.Clear();
        foreach (var item in sorted)
        {
            array.Add(item);
        }
    }

    private async Task SeedEverythingAsync()
    {
        var budgetId = await Mediator.Send(new CreateBudgetCommand(
            "Home",
            [new("Food"), new("Rent"), new("Savings")],
            [new CreateAccountDTO(new(100, "EUR"), "Bank"), new CreateAccountDTO(new(500, "USD"), "Dollars")],
            [new InitialFundAmountDTO("Food", new(100, "EUR")), new InitialFundAmountDTO("Savings", new(500, "USD"))]));
        var budget = await Mediator.Send(new GetBudgetQuery(budgetId));
        var bank = budget.Accounts.Single(x => x.Name == "Bank").Id;
        var dollars = budget.Accounts.Single(x => x.Name == "Dollars").Id;
        await SetCreatedAtOfInitialRowsAsync(budgetId, bank, "EUR", Date.AddHours(1));
        await SetCreatedAtOfInitialRowsAsync(budgetId, dollars, "USD", Date.AddHours(2));
        var wallet = await SeedAccountAsync(budgetId);
        var food = FundId(budget, "Food");
        var rent = FundId(budget, "Rent");
        var savings = FundId(budget, "Savings");

        await Mediator.Send(new CreateIncomeCommand(
            new(3000, "EUR"),
            bank,
            [new(rent, 0, AllocationStepType.Fixed, 900), new(savings, 1, AllocationStepType.Percent, 10), new(food, 2, AllocationStepType.Remainder)],
            Date,
            "Salary"));
        await SeedExpenseAsync(bank, food, 45.5m, Date.AddDays(1));
        await Mediator.Send(new CreateAccountTransferCommand(bank, wallet, new(200, "EUR"), Date.AddDays(2), "Cash"));
        await Mediator.Send(new CreateCurrencyExchangeCommand(bank, dollars, new(108.5m, "USD"), new(100, "EUR"), Date.AddDays(3), null));
        await SeedAllocationAsync(budgetId, "EUR", Date.AddDays(4), new FundAmount(food, -50), new FundAmount(rent, 50));
        await SeedTemplateAsync(budgetId, "Salary", new AllocationStepDTO(rent, 0, AllocationStepType.Fixed, 900), new AllocationStepDTO(food, 1, AllocationStepType.Remainder));
        await SeedAccountAsync(budgetId, 7, isArchived: true);
        await Mediator.Send(new UpdateUserPreferencesCommand("dark", "dd.MM.yyyy", "PLN", ["PLN", "EUR"], "pl"));
        await Mediator.Send(new UpdateDashboardCommand(budgetId, UserPreferencesTestData.ThreeColumns));
    }

    private async Task<(BudgetDTO Budget, BudgetFeedDTO Feed, BudgetStatisticsDTO Statistics, IEnumerable<AllocationTemplateDTO> Templates, CurrentUserPreferencesDTO Preferences)> QueryAllAsync(Guid budgetId)
        => (
            await Mediator.Send(new GetBudgetQuery(budgetId)),
            await Mediator.Send(new GetBudgetFeedQuery(budgetId, new BudgetFeedFiltersDTO { Limit = 200 })),
            await Mediator.Send(new GetBudgetStatisticsQuery(budgetId, new FeedItemFiltersDTO())),
            await Mediator.Send(new GetAllocationTemplatesQuery(budgetId)),
            await Mediator.Send(new GetUserPreferencesQuery()));

    private async Task<(UserDataDTO Exported, UserDataDTO Imported)> ImportAsNewUserAsync()
    {
        var exported = await Mediator.Send(new GetUserDataQuery());
        await MockAuthenticatedUserAsync();
        await Mediator.Send(ImportCommandOf(exported));
        var imported = await Mediator.Send(new GetUserDataQuery());
        return (exported.Data, imported.Data);
    }

    /// <summary>
    /// Rows saved together share their creation time, and the feed would order them by id.
    /// </summary>
    private async Task SetCreatedAtOfInitialRowsAsync(Guid budgetId, Guid accountId, string currency, DateTimeOffset createdAt)
    {
        await DbContext.AccountTransactions.Where(x => x.AccountId == accountId && x.IsInitial).ExecuteUpdateAsync(x => x.SetProperty(t => t.CreatedAt, createdAt));
        await DbContext.Allocations.Where(x => x.BudgetId == budgetId && x.IsInitial && x.Currency == currency).ExecuteUpdateAsync(x => x.SetProperty(a => a.CreatedAt, createdAt.AddMinutes(1)));
    }

    private async Task SeedArchivedAccountAsync(Guid budgetId, string name)
    {
        var id = await Mediator.Send(new CreateAccountCommand(budgetId, new Money(0, "EUR"), name));
        await Mediator.Send(new UpdateAccountCommand(id, name, IsArchived: true));
    }
}
