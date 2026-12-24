using BudgetManager.Application.Commands;
using BudgetManager.Application.Models;
using BudgetManager.Application.Queries;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Enums;
using BudgetManager.Domain.Models;
using Microsoft.EntityFrameworkCore;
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
        var ledger = await GetLedgerAsync(id);
        ledger.Budgets.ShouldHaveSingleItem().Funds.Count.ShouldBe(5);
        ledger.Accounts.Count.ShouldBe(3);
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
        (await GetLedgerAsync(id)).Budgets.Select(x => x.Name).ShouldBe(["Household", "Business", "Travel"], ignoreOrder: true);
    }

    [Fact]
    public async Task CreateLedger_WhenCalled_ShouldCreateLedgerWithBudgetsAndAccounts()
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
        var ledger = await GetLedgerAsync(id);
        ledger.ShouldSatisfyAllConditions(
            x => x.OwnerId.ShouldBe(userId),
            x => x.Name.ShouldBe(command.Name),
            x => x.Budgets.ShouldHaveSingleItem().Name.ShouldBe("[budget name]"),
            x => x.Budgets.Single().Funds.ShouldHaveSingleItem().Name.ShouldBe("[fund name]"),
            x => x.Accounts.Select(a => (a.Name, a.Transactions.Single().Value, a.Transactions.Single().IsInitial)).ShouldBe([
                ("[account name 1]", new Money(123, "EUR"), true),
                ("[account name 2]", new Money(0, "EUR"), true),
                ("[account name 3]", new Money(-123, "EUR"), true)], ignoreOrder: true));
    }

    private static CreateLedgerCommand LedgerWithInitialBalances(IEnumerable<InitialFundAmountDTO>? allocations, params CreateAccountDTO[] accounts) => new(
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
        FundBalance(ledger, "Household", "Food").ShouldBe(new Balance([new Money(60, "EUR")]), ignoreOrder: true);
        FundBalance(ledger, "Household", "Savings").ShouldBe(new Balance([new Money(40, "EUR")]), ignoreOrder: true);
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
        var allocation = (await GetAllocationsAsync(id)).ShouldHaveSingleItem();
        allocation.ShouldSatisfyAllConditions(
            x => x.IsInitial.ShouldBeTrue(),
            x => x.Currency.ShouldBe("EUR"),
            x => x.Date.ShouldBe(default),
            x => x.Transactions.ShouldHaveSingleItem().Amount.ShouldBe(100));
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
        var allocation = (await GetAllocationsAsync(id)).ShouldHaveSingleItem();
        allocation.Steps.OrderBy(x => x.Sequence).Select(x => (x.Sequence, x.Type, x.Value)).ShouldBe([
            (0, AllocationStepType.Fixed, 60m),
            (1, AllocationStepType.Fixed, 40m)]);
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
        var allocations = await GetAllocationsAsync(id);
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
        (await DbContext.Allocations.AnyAsync(x => x.LedgerId == id)).ShouldBeFalse();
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
        FundBalance(ledger, "Household", "Food").ShouldBe(new Balance([new Money(100, "EUR"), new Money(20, "USD")]), ignoreOrder: true);
        FundBalance(ledger, "Household", "Savings").ShouldBe(new Balance([new Money(30, "USD")]), ignoreOrder: true);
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
        FundBalance(ledger, "Household", "Savings").ShouldBe(new Balance([new Money(70, "EUR")]), ignoreOrder: true);
        FundBalance(ledger, "Travel", "Savings").ShouldBe(new Balance([new Money(30, "EUR")]), ignoreOrder: true);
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
            Add(valid with { Budgets = [] }, "Budgets cannot be empty.");
            Add(valid with { Budgets = [validBudget, validBudget with { Name = string.Empty }] }, "Budget name cannot be empty.");
            Add(valid with { Budgets = [validBudget with { Name = string.Empty }] }, "Budget name cannot be empty.");
            Add(valid with { Budgets = [validBudget with { Name = tooLongName }] }, $"Budget name value is too long. Max length is {Constants.MaxNameLength}.");
            Add(valid with { Budgets = [validBudget with { Funds = [] }] }, "Funds cannot be empty.");
            Add(valid with { Budgets = [validBudget with { Funds = [validFund with { Name = string.Empty }] }] }, "Fund name cannot be empty.");
            Add(valid with { Budgets = [validBudget with { Funds = [validFund with { Name = tooLongName }] }] }, $"Fund name value is too long. Max length is {Constants.MaxNameLength}.");
            Add(valid with { InitialFundAmounts = [null!] }, "Initial allocation cannot be empty.");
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
    public async Task CreateLedger_WhenInitialAllocationsDoNotAddUp_ShouldThrowDomainExceptionAndCreateNothing()
    {
        // Arrange
        var userId = await MockAuthenticatedUserAsync();
        var command = LedgerWithInitialBalances([new("Household", "Food", new(60, "EUR"))]);

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(command));
        ex.Message.ShouldBe("Initial allocations in EUR must add up to 100 (got 60).");
        (await DbContext.Ledgers.AnyAsync(x => x.OwnerId == userId)).ShouldBeFalse();
    }

    private Task<Ledger> GetLedgerAsync(Guid id)
        => DbContext.Ledgers
            .AsNoTracking()
            .AsSplitQuery()
            .Include(x => x.Budgets).ThenInclude(x => x.Funds)
            .Include(x => x.Accounts).ThenInclude(x => x.Transactions)
            .SingleAsync(x => x.Id == id);

    private Task<List<Allocation>> GetAllocationsAsync(Guid ledgerId)
        => DbContext.Allocations
            .AsNoTracking()
            .Include(x => x.Steps)
            .Include(x => x.Transactions)
            .Where(x => x.LedgerId == ledgerId)
            .ToListAsync();
}
