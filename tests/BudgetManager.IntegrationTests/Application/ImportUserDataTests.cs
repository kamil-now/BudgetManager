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

    [Fact]
    public async Task ImportUserData_WhenFileIsExported_ShouldRestoreEverything()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        await SeedEverythingAsync();
        var exported = await Mediator.Send(new GetUserDataQuery());
        var ledgersOfA = await Mediator.Send(new GetLedgersQuery());
        var resultsOfA = await QueryAllAsync(ledgersOfA.Single().Id);
        await MockAuthenticatedUserAsync();

        // Act
        await Mediator.Send(ImportCommandOf(exported));

        // Assert
        var ledgersOfB = await Mediator.Send(new GetLedgersQuery());
        var resultsOfB = await QueryAllAsync(ledgersOfB.Single().Id);
        var reexported = await Mediator.Send(new GetUserDataQuery());
        resultsOfB.ShouldSatisfyAllConditions(
            x => WithoutIds(x.Ledger).ShouldBe(WithoutIds(resultsOfA.Ledger)),
            x => WithoutIds(x.Feed).ShouldBe(WithoutIds(resultsOfA.Feed)),
            x => WithoutIds(x.Statistics).ShouldBe(WithoutIds(resultsOfA.Statistics)),
            x => WithoutIds(x.Templates).ShouldBe(WithoutIds(resultsOfA.Templates)),
            x => WithoutIds(x.Preferences).ShouldBe(WithoutIds(resultsOfA.Preferences)));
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
        var ledger = await SeedLedgerAsync();
        var incomeId = await SeedIncomeAsync(ledger.Accounts.Single().Id, Date, new FundAmount(FundId(ledger, "Food"), 30), new FundAmount(FundId(ledger, "Rent"), 20));
        await DbContext.AllocationSteps
            .Where(x => x.Allocation.IncomeId == incomeId && x.Type == AllocationStepType.Remainder)
            .ExecuteUpdateAsync(x => x.SetProperty(s => s.Type, AllocationStepType.Fixed).SetProperty(s => s.Value, 20m));

        // Act
        var (exported, imported) = await ImportAsNewUserAsync();

        // Assert
        imported.Ledgers.Single().Accounts.Single().Incomes.Single().Allocation!.Steps.Select(x => x.Type).ShouldBe([StepType.Fixed, StepType.Fixed]);
        Normalized(imported).ShouldBe(Normalized(exported));
    }

    [Fact]
    public async Task ImportUserData_WhenAllocationHasOnlyPercentSteps_ShouldRestoreIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();
        var rent = FundId(ledger, "Rent");
        var incomeId = await Mediator.Send(new CreateIncomeCommand(
            new(100, "EUR"),
            ledger.Accounts.Single().Id,
            [new(FundId(ledger, "Food"), 0, AllocationStepType.Percent, 40), new(rent, 1, AllocationStepType.Remainder)],
            Date,
            "Income"));
        await DbContext.AllocationSteps.Where(x => x.Allocation.IncomeId == incomeId && x.FundId == rent).ExecuteDeleteAsync();
        await DbContext.FundTransactions.Where(x => x.Allocation.IncomeId == incomeId && x.FundId == rent).ExecuteDeleteAsync();

        // Act
        var (exported, imported) = await ImportAsNewUserAsync();

        // Assert
        imported.Ledgers.Single().Accounts.Single().Incomes.Single().Allocation!.Steps.Single().Type.ShouldBe(StepType.Percent);
        Normalized(imported).ShouldBe(Normalized(exported));
    }

    [Fact]
    public async Task ImportUserData_WhenLedgerHasInitialAllocation_ShouldRestoreIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        await SeedLedgerWithInitialAllocationAsync();

        // Act
        var (exported, imported) = await ImportAsNewUserAsync();

        // Assert
        imported.Ledgers.Single().InitialAllocations.Count.ShouldBe(1);
        Normalized(imported).ShouldBe(Normalized(exported));
    }

    [Fact]
    public async Task ImportUserData_WhenIncomeIsMoreThanItsAllocation_ShouldRestoreIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();
        var cash = ledger.Accounts.Single().Id;
        var incomeId = await SeedIncomeAsync(cash, Date, new FundAmount(FundId(ledger, "Food"), 60), new FundAmount(FundId(ledger, "Rent"), 40));
        await Mediator.Send(new UpdateIncomeCommand(incomeId, cash, new(150, "EUR"), Date, "Income", null));

        // Act
        var (exported, imported) = await ImportAsNewUserAsync();

        // Assert
        imported.Ledgers.Single().Accounts.Single().Incomes.Single().ShouldSatisfyAllConditions(
            x => x.Amount.ShouldBe(150),
            x => x.Allocation!.Amounts.Sum(a => a.Amount).ShouldBe(100));
        Normalized(imported).ShouldBe(Normalized(exported));
    }

    [Fact]
    public async Task ImportUserData_WhenExpenseHasNoFund_ShouldRestoreIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();
        var expenseId = await SeedExpenseAsync(ledger.Accounts.Single().Id, FundId(ledger, "Food"), 10, Date);
        await DbContext.AccountTransactions.Where(x => x.Id == expenseId).ExecuteUpdateAsync(x => x.SetProperty(t => t.FundId, (Guid?)null));

        // Act
        var (exported, imported) = await ImportAsNewUserAsync();

        // Assert
        imported.Ledgers.Single().Accounts.Single().Expenses.Single().Fund.ShouldBeNull();
        Normalized(imported).ShouldBe(Normalized(exported));
    }

    [Fact]
    public async Task ImportUserData_WhenAccountHasNoInitialBalance_ShouldRestoreIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();
        var cash = ledger.Accounts.Single().Id;
        await DbContext.AccountTransactions.Where(x => x.AccountId == cash && x.IsInitial).ExecuteDeleteAsync();

        // Act
        var (exported, imported) = await ImportAsNewUserAsync();

        // Assert
        imported.Ledgers.Single().Accounts.Single().InitialBalance.ShouldBeNull();
        Normalized(imported).ShouldBe(Normalized(exported));
    }

    [Fact]
    public async Task ImportUserData_WhenInitialBalanceIsZero_And_HasTitle_ShouldRestoreIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();
        var cash = ledger.Accounts.Single().Id;
        await DbContext.AccountTransactions.Where(x => x.AccountId == cash && x.IsInitial).ExecuteUpdateAsync(x => x.SetProperty(t => t.Title, "Opening"));

        // Act
        var (exported, imported) = await ImportAsNewUserAsync();

        // Assert
        imported.Ledgers.Single().Accounts.Single().InitialBalance!.ShouldSatisfyAllConditions(
            x => x.Amount.ShouldBe(0),
            x => x.Title.ShouldBe("Opening"));
        Normalized(imported).ShouldBe(Normalized(exported));
    }

    [Fact]
    public async Task ImportUserData_WhenArchivedAccountsShareName_ShouldRestoreThem()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();
        await SeedArchivedAccountAsync(ledger.Id, "Twin");
        await SeedArchivedAccountAsync(ledger.Id, "Twin");

        // Act
        var (exported, imported) = await ImportAsNewUserAsync();

        // Assert
        imported.Ledgers.Single().Accounts.Where(x => x.Archived).Select(x => x.Name).ShouldBe(["Twin", "Twin"]);
        Normalized(imported).ShouldBe(Normalized(exported));
    }

    [Fact]
    public async Task ImportUserData_WhenArchivedFundHasExpense_ShouldRestoreIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();
        await SeedExpenseAsync(ledger.Accounts.Single().Id, FundId(ledger, "Food"), 10, Date);
        await ArchiveFundAsync(ledger, "Food");

        // Act
        var (exported, imported) = await ImportAsNewUserAsync();

        // Assert
        var importedLedger = imported.Ledgers.Single();
        var archivedFund = importedLedger.Budgets.Single().Funds.Single(x => x.Archived);
        importedLedger.Accounts.Single().Expenses.Single().Fund.ShouldBe(archivedFund.Id);
        Normalized(imported).ShouldBe(Normalized(exported));
    }

    [Fact]
    public async Task ImportUserData_WhenLedgerHasNoBudgets_ShouldRestoreIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();
        await DbContext.Budgets.Where(x => x.LedgerId == ledger.Id).ExecuteDeleteAsync();

        // Act
        var (exported, imported) = await ImportAsNewUserAsync();

        // Assert
        imported.Ledgers.Single().Budgets.ShouldBeEmpty();
        Normalized(imported).ShouldBe(Normalized(exported));
    }

    [Fact]
    public async Task ImportUserData_WhenTemplatePercentsExceedWhole_ShouldRestoreIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();
        var food = FundId(ledger, "Food");
        var templateId = await SeedTemplateAsync(
            ledger.Id,
            "Salary",
            new AllocationStepDTO(food, 0, AllocationStepType.Percent, 50),
            new AllocationStepDTO(FundId(ledger, "Rent"), 1, AllocationStepType.Percent, 40),
            new AllocationStepDTO(food, 2, AllocationStepType.Remainder));
        await DbContext.AllocationTemplateSteps.Where(x => x.AllocationTemplateId == templateId && x.Sequence == 1).ExecuteUpdateAsync(x => x.SetProperty(s => s.Value, 60m));

        // Act
        var (exported, imported) = await ImportAsNewUserAsync();

        // Assert
        imported.Ledgers.Single().AllocationTemplates.Single().Steps.Select(x => x.Value).ShouldBe([50, 60, null]);
        Normalized(imported).ShouldBe(Normalized(exported));
    }

    [Fact]
    public async Task ImportUserData_WhenIncomesShareDate_ShouldKeepTheirOrder()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();
        var cash = ledger.Accounts.Single().Id;
        var food = FundId(ledger, "Food");
        await SeedIncomeAsync(cash, Date, new FundAmount(food, 1));
        await SeedIncomeAsync(cash, Date, new FundAmount(food, 2));

        // Act
        var (exported, imported) = await ImportAsNewUserAsync();

        // Assert
        imported.Ledgers.Single().Accounts.Single().Incomes.Select(x => x.Amount).ShouldBe([1, 2]);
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
        var expected = JsonSerializer.Deserialize<UserDataFileDTO>(UserDataTestData.VersionOne, UserDataFileDTO.JsonOptions)!;
        Normalized(exported.Data).ShouldBe(Normalized(expected.Data));
    }

    [Fact]
    public async Task ImportUserData_WhenAccountHasData_ShouldKeepItsLedgers_And_ReplacePreferences()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();
        await Mediator.Send(new UpdateUserPreferencesCommand("light", "yyyy-MM-dd", "PLN", ["PLN"], "pl", DashboardLayout.Default));

        // Act
        await Mediator.Send(UserDataTestData.Command());

        // Assert
        var ledgers = await Mediator.Send(new GetLedgersQuery());
        var preferences = await Mediator.Send(new GetUserPreferencesQuery());
        ledgers.Select(x => x.Name).ShouldBe([ledger.Name, "Home"], ignoreOrder: true);
        preferences.ShouldSatisfyAllConditions(
            x => x.Theme.ShouldBe("dark"),
            x => x.DateFormat.ShouldBe("dd.MM.yyyy"),
            x => x.DefaultCurrency.ShouldBe("EUR"),
            x => x.FavoriteCurrencies.ShouldBe(["EUR", "USD"]),
            x => x.Language.ShouldBe("en"));
    }

    [Fact]
    public async Task ImportUserData_WhenFileIsImportedTwice_ShouldAddLedgersAgain()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        await Mediator.Send(UserDataTestData.Command());

        // Act
        await Mediator.Send(UserDataTestData.Command());

        // Assert
        (await Mediator.Send(new GetLedgersQuery())).Select(x => x.Name).ShouldBe(["Home", "Home"]);
    }

    [Fact]
    public async Task ImportUserData_WhenLastLedgerIsInvalid_ShouldChangeNothing()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var command = UserDataTestData.Command(file =>
        {
            var ledgers = file["data"]!["ledgers"]!.AsArray();
            ledgers.Add(ledgers[0]!.DeepClone());
            ledgers[1]!["transfers"]![0]!["to"] = 1;
        });

        // Act & Assert
        await Should.ThrowAsync<ValidationException>(() => Mediator.Send(command));
        (await Mediator.Send(new GetLedgersQuery())).ShouldBeEmpty();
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
            file["data"] = "content that version 1 cannot read";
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
            Add(UserDataTestData.Edit(file => file["data"]!["ledgers"] = null), "The file is not valid at $.ledgers.");
            Add(UserDataTestData.Edit(file => file["data"]!["ledgers"]![0] = null), "The file is not valid at $.ledgers[0].");
            Add(UserDataTestData.Edit(file => file["data"]!["ledgers"]![0]!["accounts"]![0]!["incomes"]![0]!["allocation"]!["steps"]![0] = null), "The file is not valid at $.ledgers[0].accounts[0].incomes[0].allocation.steps[0].");
            Add(UserDataTestData.Edit(file => file["data"]!["ledgers"]![0]!.AsObject().Remove("name")), "The file is not valid at $.ledgers[0].");
            Add(UserDataTestData.Edit(file => file["data"]!["ledgers"]![0]!["unknown"] = 1), "The file is not valid at $.ledgers[0].unknown.");
            Add(UserDataTestData.VersionOne.Replace("\"name\": \"Home\",", "\"name\": \"Home\", \"name\": \"Home\","), "The file is not valid at $.ledgers[0].name.");
            Add(UserDataTestData.Edit(file => file["data"]!["ledgers"]![0]!["accounts"]![0]!["incomes"]![0]!["amount"] = "3000"), "The file is not valid at $.ledgers[0].accounts[0].incomes[0].amount.");
            Add(UserDataTestData.Edit(file => file["data"]!["ledgers"]![0]!["accounts"]![0]!["incomes"]![0]!["allocation"]!["steps"]![0]!["type"] = "unknown"), "The file is not valid at $.ledgers[0].accounts[0].incomes[0].allocation.steps[0].type.");
            Add(UserDataTestData.Edit(file => file["data"]!["ledgers"]![0]!["Name"] = file["data"]!["ledgers"]![0]!["name"]!.DeepClone()), "The file is not valid at $.ledgers[0].Name.");
            Add(UserDataTestData.VersionOne.Replace("\"name\": \"Home\",", "\"name\": \"Home\", \"\\ud800\": [null],"), "The file is not valid at $.ledgers[0].");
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
            Add(UserDataTestData.Edit(file => file["data"]!["ledgers"]![0]!["accounts"]![3]!["archived"] = false), "ledgers[0]: Account with name Wallet already exists in the ledger.");
            Add(UserDataTestData.Edit(file => file["data"]!["ledgers"]![0]!["allocationTemplates"]!.AsArray().Add(file["data"]!["ledgers"]![0]!["allocationTemplates"]![0]!.DeepClone())), "ledgers[0].allocationTemplates: Allocation template with name Salary already exists in the ledger.");
            Add(UserDataTestData.Edit(file => file["data"]!["ledgers"]![0]!["transfers"]![0]!["to"] = 1), "ledgers[0].transfers[0]: Transfer target account must be different from the source account.");
            Add(UserDataTestData.Edit(file => file["data"]!["ledgers"]![0]!["allocations"]![0]!["amounts"]!.AsArray().Add(new JsonObject { ["fund"] = 3, ["amount"] = 1 })), "ledgers[0].allocations[0]: Every allocated amount needs a step of its fund.");
            Add(UserDataTestData.Edit(file => file["data"]!["ledgers"]![0]!["accounts"]![0]!["incomes"]![0]!["allocation"]!["amounts"]![0]!["amount"] = 4000), "ledgers[0].accounts[0].incomes[0].allocation: Allocated amounts cannot be more than the income.");
            Add(UserDataTestData.Edit(file => file["data"]!["ledgers"]![0]!["allocations"]![0]!["amounts"]![0]!["amount"] = 0), "ledgers[0].allocations[0]: Allocated amount cannot be zero.");
            Add(UserDataTestData.Edit(file => file["data"]!["ledgers"]![0]!["exchanges"]![0]!["bought"]!["currency"] = "EUR"), "ledgers[0].exchanges[0]: Buy and sell values cannot have the same currency.");
            Add(UserDataTestData.Edit(file => file["data"]!["preferences"]!["dashboard"]!["columns"]![0]!["width"] = 50), "preferences: Dashboard column widths must each be at least 10 and add up to 100.");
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
        var command = UserDataTestData.Command(file => file["data"]!["ledgers"]![0]!["accounts"]![0]!["incomes"]![0]!["date"] = "2026-11-02T10:00:00+02:00");

        // Act
        await Mediator.Send(command);

        // Assert
        var income = (await Mediator.Send(new GetUserDataQuery())).Data.Ledgers.Single().Accounts[0].Incomes[0];
        income.Date.ShouldBe(new DateTimeOffset(2026, 11, 2, 8, 0, 0, TimeSpan.Zero));
    }

    private static ImportUserDataCommand ImportCommandOf(UserDataFileDTO file)
        => new(file.FormatVersion, JsonSerializer.SerializeToElement(file.Data, UserDataFileDTO.JsonOptions));

    /// <summary>
    /// The export without what a file does not hold: the order of fund rows inside one item and of initial allocations that share a creation time.
    /// </summary>
    private static string Normalized(UserDataDTO data)
    {
        var node = JsonSerializer.SerializeToNode(data, UserDataFileDTO.JsonOptions)!;
        foreach (var ledger in node["ledgers"]!.AsArray())
        {
            SortBy(ledger!["initialAllocations"]!.AsArray(), "currency");
        }
        SortAmounts(node);
        return node.ToJsonString();
    }

    /// <summary>
    /// The result without database ids, which differ between users, and without the order of fund rows inside one feed item.
    /// </summary>
    private static string WithoutIds(object? result)
    {
        var node = JsonSerializer.SerializeToNode(result, JsonSerializerOptions.Web);
        RemoveIds(node);
        return node?.ToJsonString() ?? "null";
    }

    private static void RemoveIds(JsonNode? node)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (var (name, value) in obj.ToArray())
                {
                    if (value is JsonValue text && text.TryGetValue<string>(out var s) && Guid.TryParse(s, out _))
                    {
                        obj.Remove(name);
                    }
                    else
                    {
                        RemoveIds(value);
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
                    RemoveIds(item);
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
        var ledgerId = await Mediator.Send(new CreateLedgerCommand(
            "Home",
            [new CreateBudgetDTO("Household", [new("Food"), new("Rent")]), new CreateBudgetDTO("Plans", [new("Savings")])],
            [new CreateAccountDTO(new(100, "EUR"), "Bank"), new CreateAccountDTO(new(500, "USD"), "Dollars")],
            [new InitialFundAmountDTO("Household", "Food", new(100, "EUR")), new InitialFundAmountDTO("Plans", "Savings", new(500, "USD"))]));
        var ledger = await Mediator.Send(new GetLedgerQuery(ledgerId));
        var bank = ledger.Accounts.Single(x => x.Name == "Bank").Id;
        var dollars = ledger.Accounts.Single(x => x.Name == "Dollars").Id;
        await SetCreatedAtOfInitialRowsAsync(ledgerId, bank, "EUR", Date.AddHours(1));
        await SetCreatedAtOfInitialRowsAsync(ledgerId, dollars, "USD", Date.AddHours(2));
        var wallet = await SeedAccountAsync(ledgerId);
        var food = FundId(ledger, "Food");
        var rent = FundId(ledger, "Rent");
        var savings = FundId(ledger, "Savings");

        await Mediator.Send(new CreateIncomeCommand(
            new(3000, "EUR"),
            bank,
            [new(rent, 0, AllocationStepType.Fixed, 900), new(savings, 1, AllocationStepType.Percent, 10), new(food, 2, AllocationStepType.Remainder)],
            Date,
            "Salary"));
        await SeedExpenseAsync(bank, food, 45.5m, Date.AddDays(1));
        await Mediator.Send(new CreateAccountTransferCommand(bank, wallet, new(200, "EUR"), Date.AddDays(2), "Cash"));
        await Mediator.Send(new CreateCurrencyExchangeCommand(bank, dollars, new(108.5m, "USD"), new(100, "EUR"), Date.AddDays(3), null));
        await SeedAllocationAsync(ledgerId, "EUR", Date.AddDays(4), new FundAmount(food, -50), new FundAmount(rent, 50));
        await SeedTemplateAsync(ledgerId, "Salary", new AllocationStepDTO(rent, 0, AllocationStepType.Fixed, 900), new AllocationStepDTO(food, 1, AllocationStepType.Remainder));
        await SeedAccountAsync(ledgerId, 7, isArchived: true);
        await Mediator.Send(new UpdateUserPreferencesCommand("dark", "dd.MM.yyyy", "PLN", ["PLN", "EUR"], "pl", UserPreferencesTestData.ThreeColumns));
    }

    private async Task<(LedgerDTO Ledger, LedgerFeedDTO Feed, LedgerStatisticsDTO? Statistics, IEnumerable<AllocationTemplateDTO> Templates, UserPreferencesDTO Preferences)> QueryAllAsync(Guid ledgerId)
        => (
            await Mediator.Send(new GetLedgerQuery(ledgerId)),
            await Mediator.Send(new GetLedgerFeedQuery(ledgerId, new LedgerFeedFiltersDTO { Limit = 200 })),
            await Mediator.Send(new GetLedgerStatisticsQuery(ledgerId, new LedgerStatisticsFiltersDTO { IncludeInitialBalance = true })),
            await Mediator.Send(new GetAllocationTemplatesQuery(ledgerId)),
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
    private async Task SetCreatedAtOfInitialRowsAsync(Guid ledgerId, Guid accountId, string currency, DateTimeOffset createdAt)
    {
        await DbContext.AccountTransactions.Where(x => x.AccountId == accountId && x.IsInitial).ExecuteUpdateAsync(x => x.SetProperty(t => t.CreatedAt, createdAt));
        await DbContext.Allocations.Where(x => x.LedgerId == ledgerId && x.IsInitial && x.Currency == currency).ExecuteUpdateAsync(x => x.SetProperty(a => a.CreatedAt, createdAt.AddMinutes(1)));
    }

    private async Task SeedArchivedAccountAsync(Guid ledgerId, string name)
    {
        var id = await Mediator.Send(new CreateAccountCommand(ledgerId, new Money(0, "EUR"), name));
        await Mediator.Send(new UpdateAccountCommand(id, name, IsArchived: true));
    }
}
