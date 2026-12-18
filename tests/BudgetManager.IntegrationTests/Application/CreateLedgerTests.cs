using BudgetManager.Application.Commands;
using BudgetManager.Application.Models;
using BudgetManager.Application.Queries;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Enums;
using BudgetManager.Domain.Models;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class CreateLedgerTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    [Fact]
    public async Task CreateLedger_WithWizardDefaults_ShouldCreateBudgetFundsAndAccounts()
    {
        // Arrange — the exact funds/accounts the new-ledger wizard pre-fills and POSTs.
        await MockAuthenticatedUserAsync();
        var command = new CreateLedgerCommand(
          "Default Ledger",
          [
            new("Main budget",
            [
              new("Food"),
              new("Rent"),
              new("Utilities"),
              new("Entertainment"),
              new("Savings"),
            ]),
          ],
          [
            new(new(256, "EUR"), "Cash"),
            new(new(2048, "EUR"), "Main Account"),
            new(new(4096, "EUR"), "Savings Account"),
          ],
          [
            new("Main budget", "Food", new(600, "EUR")),
            new("Main budget", "Rent", new(800, "EUR")),
            new("Main budget", "Utilities", new(200, "EUR")),
            new("Main budget", "Entertainment", new(960, "EUR")),
            new("Main budget", "Savings", new(3840, "EUR")),
          ]);

        // Act
        var id = await Mediator.Send(command);

        // Assert
        id.ShouldNotBe(Guid.Empty);
        var budget = (await EntityStore.GetAsync<Budget>(x => x.LedgerId == id, default)).ShouldHaveSingleItem();
        (await EntityStore.GetAsync<Fund>(x => x.BudgetId == budget.Id, default)).Count().ShouldBe(5);
        (await EntityStore.GetAsync<Account>(x => x.LedgerId == id, default)).Count().ShouldBe(3);
    }

    [Fact]
    public async Task CreateLedger_WhenMultipleBudgets_ShouldCreateEveryBudget()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var command = new CreateLedgerCommand(
          "Multi-budget ledger",
          [
            new("Household", [new("Groceries")]),
            new("Business", [new("Taxes")]),
            new("Travel", [new("Flights")]),
          ],
          [new(new(1000, "EUR"), "Account")],
          [new("Household", "Groceries", new(1000, "EUR"))]);

        // Act
        var id = await Mediator.Send(command);

        // Assert
        var budgets = (await EntityStore.GetAsync<Budget>(x => x.LedgerId == id, default)).ToArray();
        budgets.Length.ShouldBe(3);
        budgets.Select(x => x.Name).OrderBy(x => x)
            .ShouldBe(["Business", "Household", "Travel"]);
    }

    [Fact]
    public async Task CreateLedger_CreatesLedgerWithBudgetAndAccounts()
    {
        // Arrange
        var userId = await MockAuthenticatedUserAsync();

        var command = new CreateLedgerCommand(
          "[ledger name]",
          [new("[budget name]", [new("[fund name]")])],
          [
            new(new(123, "EUR"), "[account name 1]"),
            new(new(0, "EUR"), "[account name 2]"),
            new(new(-123, "EUR"), "[account name 3]")
          ]);

        // Act
        var id = await Mediator.Send(command);

        // Assert
        var ledger = await EntityStore.GetAsync<Ledger>(id, default);
        ledger.ShouldNotBeNull();
        ledger.OwnerId.ShouldBe(userId);
        ledger.Name.ShouldBe(command.Name);

        var commandBudget = command.Budgets.First();
        var budgets = (await EntityStore.GetAsync<Budget>(x => x.LedgerId == id, default)).ToArray();
        budgets.Length.ShouldBe(1);

        var budget = budgets.First();
        budget.ShouldNotBeNull();
        budget.LedgerId.ShouldBe(id);
        budget.Name.ShouldBe(commandBudget.Name);

        var funds = (await EntityStore.GetAsync<Fund>(x => x.BudgetId == budget.Id, default)).ToArray();
        funds.Length.ShouldBe(1);
        var commandFund = commandBudget.Funds.First();
        var fund = funds.First();

        fund.ShouldNotBeNull();
        fund.Name.ShouldBe(commandFund.Name);

        var accounts = (await EntityStore.GetAsync<Account>(x => x.LedgerId == id, default)).OrderBy(x => x.Name).ToArray();
        accounts.Length.ShouldBe(3);

        foreach (var account in accounts)
        {
            var commandAccount = command.Accounts.FirstOrDefault(x => x.Name == account.Name);
            commandAccount.ShouldNotBeNull();
            account.ShouldNotBeNull();
            account.LedgerId.ShouldBe(id);
            account.Name.ShouldBe(commandAccount.Name);

            var transactions = (await EntityStore.GetAsync<AccountTransaction>(x => x.AccountId == account.Id, default)).ToArray();
            transactions.Length.ShouldBe(1);
            var income = transactions.First();
            income.Title.ShouldBe(Constants.InitialBalanceTransactionTitle);
            income.Value.ShouldBeEquivalentTo(commandAccount.InitialBalance);
        }
    }

    private static CreateLedgerCommand LedgerWithInitialBalances(IEnumerable<InitialAllocationDTO>? allocations, params CreateAccountDTO[] accounts) => new(
        $"Ledger {Guid.NewGuid()}",
        [
            new("Household", [new("Food"), new("Savings")]),
            new("Travel", [new("Savings")]),
        ],
        accounts.Length == 0 ? [new(new(100, "EUR"), "Cash")] : accounts,
        allocations);

    private static Balance FundBalance(LedgerDTO ledger, string budget, string fund)
        => ledger.Budgets.Single(x => x.Name == budget).Funds.Single(x => x.Name == fund).Balance;

    [Fact]
    public async Task CreateLedger_WhenInitialAllocationsAreGiven_ShouldBecomeFundBalances()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var command = LedgerWithInitialBalances(
        [
            new("Household", "Food", new(60, "EUR")),
            new("Household", "Savings", new(40, "EUR")),
        ]);

        // Act
        var ledger = await Mediator.Send(new GetLedgerQuery(await Mediator.Send(command)));

        // Assert
        FundBalance(ledger, "Household", "Food").ShouldBe(new Balance { ["EUR"] = 60 }, ignoreOrder: true);
        FundBalance(ledger, "Household", "Savings").ShouldBe(new Balance { ["EUR"] = 40 }, ignoreOrder: true);
        FundBalance(ledger, "Travel", "Savings").ShouldBeEmpty();
    }

    [Fact]
    public async Task CreateLedger_WhenInitialAllocationsAreGiven_ShouldCreateInitialAllocationWithTheirRows()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var command = LedgerWithInitialBalances([new("Household", "Food", new(100, "EUR"))]);

        // Act
        var id = await Mediator.Send(command);

        // Assert
        var allocationId = (await EntityStore.GetAsync<Allocation>(x => x.LedgerId == id)).ShouldHaveSingleItem().Id;
        var allocation = await EntityStore.GetAsync<Allocation>(allocationId, [x => x.Transactions]);
        allocation.ShouldSatisfyAllConditions(
            x => x.IsInitial.ShouldBeTrue(),
            x => x.Currency.ShouldBe("EUR"),
            x => x.Date.ShouldBe(default));
        allocation.Transactions.ShouldHaveSingleItem().ShouldSatisfyAllConditions(
            x => x.Value.ShouldBe(new(100, "EUR")),
            x => x.Date.ShouldBe(default));
    }

    [Fact]
    public async Task CreateLedger_WhenInitialAllocationsAreGiven_ShouldStoreThemAsFixedSteps()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var command = LedgerWithInitialBalances(
        [
            new("Household", "Food", new(60, "EUR")),
            new("Household", "Savings", new(40, "EUR")),
        ]);

        // Act
        var id = await Mediator.Send(command);

        // Assert
        var allocation = (await EntityStore.GetAsync<Allocation>(x => x.LedgerId == id)).ShouldHaveSingleItem();
        (await StepsAsync(allocation.Id)).Select(x => (x.Sequence, x.Type, x.Value)).ShouldBe([
            (0, AllocationType.Fixed, (decimal?)60),
            (1, AllocationType.Fixed, (decimal?)40)]);
    }

    [Fact]
    public async Task CreateLedger_WhenAccountsHaveInitialBalances_ShouldMarkThemInitial()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var command = LedgerWithInitialBalances([new("Household", "Food", new(125, "EUR"))], new CreateAccountDTO(new(100, "EUR"), "Cash"), new CreateAccountDTO(new(25, "EUR"), "Card"));

        // Act
        var id = await Mediator.Send(command);

        // Assert
        var accountIds = (await EntityStore.GetAsync<Account>(x => x.LedgerId == id)).Select(x => x.Id).ToArray();
        var transactions = await EntityStore.GetAsync<AccountTransaction>(x => accountIds.Contains(x.AccountId));
        transactions.Count().ShouldBe(2);
        transactions.ShouldAllBe(x => x.IsInitial);
    }

    [Fact]
    public async Task CreateLedger_WhenInitialAllocationsAreInSeveralCurrencies_ShouldCreateOneInitialAllocationPerCurrency()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var command = LedgerWithInitialBalances(
            [
                new("Household", "Food", new(70, "EUR")),
                new("Household", "Savings", new(30, "EUR")),
                new("Household", "Food", new(20, "USD")),
            ],
            new CreateAccountDTO(new(100, "EUR"), "Cash"),
            new CreateAccountDTO(new(20, "USD"), "Wallet"));

        // Act
        var id = await Mediator.Send(command);

        // Assert
        var allocations = new List<Allocation>();
        foreach (var allocationId in (await EntityStore.GetAsync<Allocation>(x => x.LedgerId == id)).Select(x => x.Id))
        {
            allocations.Add(await EntityStore.GetAsync<Allocation>(allocationId, [x => x.Transactions]));
        }
        allocations.Select(x => (x.Currency, x.Transactions.Count, x.Total)).ShouldBe([("EUR", 2, 100m), ("USD", 1, 20m)], ignoreOrder: true);
    }

    [Fact]
    public async Task CreateLedger_WhenNoInitialAllocationsAreNeeded_ShouldCreateNoAllocation()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var command = LedgerWithInitialBalances(null, new CreateAccountDTO(new(0, "EUR"), "Cash"));

        // Act
        var id = await Mediator.Send(command);

        // Assert
        (await EntityStore.ExistsAsync<Allocation>(x => x.LedgerId == id)).ShouldBeFalse();
    }

    [Fact]
    public async Task CreateLedger_WhenInitialBalancesAreInTwoCurrencies_ShouldAllocateEachCurrency()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var command = LedgerWithInitialBalances(
            [
                new("Household", "Food", new(100, "EUR")),
                new("Household", "Food", new(20, "USD")),
                new("Household", "Savings", new(30, "USD")),
            ],
            new(new(100, "EUR"), "Cash"),
            new(new(50, "USD"), "Dollars"));

        // Act
        var ledger = await Mediator.Send(new GetLedgerQuery(await Mediator.Send(command)));

        // Assert
        FundBalance(ledger, "Household", "Food").ShouldBe(new Balance { ["EUR"] = 100, ["USD"] = 20 }, ignoreOrder: true);
        FundBalance(ledger, "Household", "Savings").ShouldBe(new Balance { ["USD"] = 30 }, ignoreOrder: true);
    }

    [Fact]
    public async Task CreateLedger_WhenAllocationIsSpreadAcrossTwoBudgets_ShouldAllocateToTheNamedBudgetsFunds()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var command = LedgerWithInitialBalances(
        [
            new("Household", "Savings", new(70, "EUR")),
            new("Travel", "Savings", new(30, "EUR")),
        ]);

        // Act
        var ledger = await Mediator.Send(new GetLedgerQuery(await Mediator.Send(command)));

        // Assert
        FundBalance(ledger, "Household", "Savings").ShouldBe(new Balance { ["EUR"] = 70 }, ignoreOrder: true);
        FundBalance(ledger, "Travel", "Savings").ShouldBe(new Balance { ["EUR"] = 30 }, ignoreOrder: true);
    }

    public sealed class InvalidInitialAllocations : TheoryData<InitialAllocationDTO[]?, CreateAccountDTO[], string>
    {
        public InvalidInitialAllocations()
        {
            CreateAccountDTO[] eur100 = [new(new(100, "EUR"), "Cash")];

            Add(null, eur100, "Initial allocations in EUR must add up to 100 (got 0).");
            Add([new("Household", "Food", new(60, "EUR"))], eur100, "Initial allocations in EUR must add up to 100 (got 60).");
            Add([new("Household", "Food", new(60, "EUR")), new("Travel", "Savings", new(60, "EUR"))], eur100, "Initial allocations in EUR must add up to 100 (got 120).");
            Add([new("Travel", "Food", new(100, "EUR"))], eur100, "Initial allocation to Travel / Food does not match any fund of the ledger's budgets.");
            Add([new("Household", "Food", new(100, "EUR")), new("Household", "Food", new(10, "USD"))], eur100, "Nothing to allocate in USD.");
            Add([new("Household", "Food", new(10, "EUR"))], [new(new(-10, "EUR"), "Cash")], "Nothing to allocate in EUR.");
        }
    }

    [Theory]
    [ClassData(typeof(InvalidInitialAllocations))]
    public async Task CreateLedger_WhenInitialAllocationsAreInvalid_ShouldThrowValidationException(InitialAllocationDTO[]? allocations, CreateAccountDTO[] accounts, string expectedError)
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var command = LedgerWithInitialBalances(allocations, accounts);

        // Act & Assert
        var ex = await Should.ThrowAsync<ValidationException>(() => Mediator.Send(command));
        ex.Message.ShouldBe(expectedError);
    }

    public sealed class InvalidCommands : TheoryData<CreateLedgerCommand, string>
    {
        public InvalidCommands()
        {
            CreateLedgerCommand valid = new(
                "[ledger name]",
                [new("[budget name]", [new("[fund name]")])],
                [new(new(123, "EUR"), "[account name]")],
                [new("[budget name]", "[fund name]", new(123, "EUR"))]);
            var tooLongName = new string('b', Constants.MaxNameLength + 1);
            var validAccount = valid.Accounts.First();
            var validBudget = valid.Budgets.First();
            var validFund = validBudget.Funds.First();

            Add(valid with { Name = string.Empty }, "Ledger name cannot be empty.");
            Add(valid with { Name = tooLongName }, $"Ledger name value is too long. Max length is {Constants.MaxNameLength}.");
            Add(valid with { Accounts = [null!] }, "Account cannot be empty.");
            Add(valid with { Budgets = [null!] }, "Budget cannot be empty.");
            Add(valid with { Budgets = [validBudget with { Funds = [null!] }] }, "Fund cannot be empty.");
            Add(valid with { Accounts = [] }, "Accounts cannot be empty.");
            Add(valid with { Accounts = [validAccount with { Name = string.Empty }] }, "Account name cannot be empty.");
            Add(valid with { Accounts = [validAccount with { Name = tooLongName }] }, $"Account name value is too long. Max length is {Constants.MaxNameLength}.");
            Add(valid with { Accounts = [validAccount with { InitialBalance = new(1, "USDD") }] }, $"InitialBalance of {validAccount.Name} currency value 'USDD' is not a valid currency code.");
            Add(valid with { Accounts = [validAccount with { InitialBalance = new(1, "USD1") }] }, $"InitialBalance of {validAccount.Name} currency value 'USD1' is not a valid currency code.");
            Add(valid with { Accounts = [validAccount with { InitialBalance = new(1.234m, "USD") }] }, $"InitialBalance of {validAccount.Name} amount value '1.234' cannot have more than {Constants.MoneyDecimalPlaces} decimal places.");
            Add(valid with { Accounts = [validAccount, validAccount] }, "Account names must be unique.");
            Add(valid with { Budgets = [] }, "Budgets cannot be empty.");
            Add(valid with { Budgets = [validBudget, validBudget] }, "Budget names must be unique.");
            Add(valid with { Budgets = [validBudget, validBudget with { Name = string.Empty }] }, "Budget name cannot be empty.");
            Add(valid with { Budgets = [validBudget with { Name = string.Empty }] }, "Budget name cannot be empty.");
            Add(valid with { Budgets = [validBudget with { Name = tooLongName }] }, $"Budget name value is too long. Max length is {Constants.MaxNameLength}.");
            Add(valid with { Budgets = [validBudget with { Funds = [] }] }, "Funds cannot be empty.");
            Add(valid with { Budgets = [validBudget with { Funds = [validFund with { Name = string.Empty }] }] }, "Fund name cannot be empty.");
            Add(valid with { Budgets = [validBudget with { Funds = [validFund with { Name = tooLongName }] }] }, $"Fund name value is too long. Max length is {Constants.MaxNameLength}.");
            Add(valid with { Budgets = [validBudget with { Funds = [validFund, validFund] }] }, "Fund names in a budget must be unique.");
        }
    }

    [Theory]
    [ClassData(typeof(InvalidCommands))]
    public async Task CreateLedger_WhenCommandIsInvalid_ShouldThrowValidationException(CreateLedgerCommand command, string expectedError)
    {
        // Arrange
        await MockAuthenticatedUserAsync();

        // Act & Assert
        var ex = await Should.ThrowAsync<ValidationException>(() => Mediator.Send(command));
        ex.Message.ShouldBe(expectedError);
    }

    [Fact]
    public async Task CreateLedger_WhenInitialAllocationsAreInvalid_ShouldNotCreateTheLedger()
    {
        // Arrange
        var userId = await MockAuthenticatedUserAsync();
        var command = LedgerWithInitialBalances([new("Household", "Food", new(60, "EUR"))]);

        // Act
        await Should.ThrowAsync<ValidationException>(() => Mediator.Send(command));

        // Assert
        (await EntityStore.ExistsAsync<Ledger>(x => x.OwnerId == userId, default)).ShouldBeFalse();
    }
}
