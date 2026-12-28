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

public class CreateBudgetTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    [Fact]
    public async Task CreateBudget_WhenFundsAccountsAndInitialAmountsAreGiven_ShouldCreateFundsAndAccounts()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var command = new CreateBudgetCommand(
          "Default Budget",
          [
            new("Food"),
            new("Rent"),
            new("Utilities"),
            new("Entertainment"),
            new("Savings"),
          ],
          [
            new(new(256, "EUR"), "Cash"),
            new(new(2048, "EUR"), "Main Account"),
            new(new(4096, "EUR"), "Savings Account"),
          ],
          [
            new("Food", new(600, "EUR")),
            new("Rent", new(800, "EUR")),
            new("Utilities", new(200, "EUR")),
            new("Entertainment", new(960, "EUR")),
            new("Savings", new(3840, "EUR")),
          ]);

        // Act
        var id = await Mediator.Send(command);

        // Assert
        var budget = await GetBudgetAsync(id);
        budget.Funds.Count.ShouldBe(5);
        budget.Accounts.Count.ShouldBe(3);
    }

    [Fact]
    public async Task CreateBudget_WhenFundNamesRepeat_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var command = new CreateBudgetCommand("[budget name]", [new("Food"), new("Food")], [new(new(0, "EUR"), "Cash")]);

        // Act & Assert
        await Should.ThrowAsync<DomainException>(() => Mediator.Send(command));
    }

    [Fact]
    public async Task CreateBudget_WhenCalled_ShouldCreateBudgetWithFundsAndAccounts()
    {
        // Arrange
        var userId = await MockAuthenticatedUserAsync();

        var command = new CreateBudgetCommand(
          "[budget name]",
          [new("[fund name]")],
          [
            new(new(123, "EUR"), "[account name 1]"),
            new(new(0, "EUR"), "[account name 2]"),
            new(new(-123, "EUR"), "[account name 3]")
          ]);

        // Act
        var id = await Mediator.Send(command);

        // Assert
        var budget = await GetBudgetAsync(id);
        budget.ShouldSatisfyAllConditions(
            x => x.OwnerId.ShouldBe(userId),
            x => x.Name.ShouldBe(command.Name),
            x => x.Funds.ShouldHaveSingleItem().Name.ShouldBe("[fund name]"),
            x => x.Accounts.Select(a => (a.Name, a.Transactions.Single().Value, a.Transactions.Single().IsInitial)).ShouldBe([
                ("[account name 1]", new Money(123, "EUR"), true),
                ("[account name 2]", new Money(0, "EUR"), true),
                ("[account name 3]", new Money(-123, "EUR"), true)], ignoreOrder: true));
    }

    private static CreateBudgetCommand BudgetWithInitialBalances(IEnumerable<InitialFundAmountDTO>? allocations, params CreateAccountDTO[] accounts) => new(
        $"Budget {Guid.NewGuid()}",
        [new("Food"), new("Savings")],
        accounts.Length == 0 ? [new(new(100, "EUR"), "Cash")] : accounts,
        allocations);

    private static Balance FundBalance(BudgetDTO budget, string fund)
        => budget.Funds.Single(x => x.Name == fund).Balance;

    [Fact]
    public async Task CreateBudget_WhenInitialAllocationsAreGiven_ShouldBecomeFundBalances()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var command = BudgetWithInitialBalances(
        [
            new("Food", new(60, "EUR")),
            new("Savings", new(40, "EUR")),
        ]);

        // Act
        var budget = await Mediator.Send(new GetBudgetQuery(await Mediator.Send(command)));

        // Assert
        FundBalance(budget, "Food").ShouldBe(new Balance([new Money(60, "EUR")]), ignoreOrder: true);
        FundBalance(budget, "Savings").ShouldBe(new Balance([new Money(40, "EUR")]), ignoreOrder: true);
    }

    [Fact]
    public async Task CreateBudget_WhenInitialAllocationsAreGiven_ShouldCreateInitialAllocationWithTheirRows()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var command = BudgetWithInitialBalances([new("Food", new(100, "EUR"))]);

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
    public async Task CreateBudget_WhenInitialAllocationsAreGiven_ShouldStoreThemAsFixedSteps()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var command = BudgetWithInitialBalances(
        [
            new("Food", new(60, "EUR")),
            new("Savings", new(40, "EUR")),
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
    public async Task CreateBudget_WhenInitialAllocationsAreInSeveralCurrencies_ShouldCreateOneInitialAllocationPerCurrency()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var command = BudgetWithInitialBalances(
            [
                new("Food", new(70, "EUR")),
                new("Savings", new(30, "EUR")),
                new("Food", new(20, "USD")),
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
    public async Task CreateBudget_WhenNoInitialAllocationsAreNeeded_ShouldCreateNoAllocation()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var command = BudgetWithInitialBalances(null, new CreateAccountDTO(new(0, "EUR"), "Cash"));

        // Act
        var id = await Mediator.Send(command);

        // Assert
        (await DbContext.Allocations.AnyAsync(x => x.BudgetId == id)).ShouldBeFalse();
    }

    [Fact]
    public async Task CreateBudget_WhenInitialBalancesAreInTwoCurrencies_ShouldAllocateEachCurrency()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var command = BudgetWithInitialBalances(
            [
                new("Food", new(100, "EUR")),
                new("Food", new(20, "USD")),
                new("Savings", new(30, "USD")),
            ],
            new(new(100, "EUR"), "Cash"),
            new(new(50, "USD"), "Dollars"));

        // Act
        var budget = await Mediator.Send(new GetBudgetQuery(await Mediator.Send(command)));

        // Assert
        FundBalance(budget, "Food").ShouldBe(new Balance([new Money(100, "EUR"), new Money(20, "USD")]), ignoreOrder: true);
        FundBalance(budget, "Savings").ShouldBe(new Balance([new Money(30, "USD")]), ignoreOrder: true);
    }

    public sealed class InvalidCommands : TheoryData<CreateBudgetCommand, string>
    {
        public InvalidCommands()
        {
            CreateBudgetCommand valid = new(
                "[budget name]",
                [new("[fund name]")],
                [new(new(123, "EUR"), "[account name]")],
                [new("[fund name]", new(123, "EUR"))]);
            var tooLongName = new string('b', Constants.MaxNameLength + 1);
            var validAccount = valid.Accounts.First();
            var validFund = valid.Funds.First();

            Add(valid with { Name = string.Empty }, "Budget name cannot be empty.");
            Add(valid with { Name = tooLongName }, $"Budget name value is too long. Max length is {Constants.MaxNameLength}.");
            Add(valid with { Accounts = [null!] }, "Account cannot be empty.");
            Add(valid with { Funds = [null!] }, "Fund cannot be empty.");
            Add(valid with { Accounts = [] }, "Accounts cannot be empty.");
            Add(valid with { Accounts = [validAccount with { Name = string.Empty }] }, "Account name cannot be empty.");
            Add(valid with { Accounts = [validAccount with { Name = tooLongName }] }, $"Account name value is too long. Max length is {Constants.MaxNameLength}.");
            Add(valid with { Accounts = [validAccount with { InitialBalance = new(1, "USDD") }] }, $"InitialBalance of {validAccount.Name} currency value 'USDD' is not a valid currency code.");
            Add(valid with { Accounts = [validAccount with { InitialBalance = new(1, "USD1") }] }, $"InitialBalance of {validAccount.Name} currency value 'USD1' is not a valid currency code.");
            Add(valid with { Accounts = [validAccount with { InitialBalance = new(1.234m, "USD") }] }, $"InitialBalance of {validAccount.Name} amount value '1.234' cannot have more than {Constants.MoneyDecimalPlaces} decimal places.");
            Add(valid with { Funds = [] }, "Funds cannot be empty.");
            Add(valid with { Funds = [validFund with { Name = string.Empty }] }, "Fund name cannot be empty.");
            Add(valid with { Funds = [validFund with { Name = tooLongName }] }, $"Fund name value is too long. Max length is {Constants.MaxNameLength}.");
            Add(valid with { InitialFundAmounts = [null!] }, "Initial allocation cannot be empty.");
        }
    }

    [Theory]
    [ClassData(typeof(InvalidCommands))]
    public async Task CreateBudget_WhenCommandIsInvalid_ShouldThrowValidationException(CreateBudgetCommand command, string expectedError)
    {
        // Arrange
        await MockAuthenticatedUserAsync();

        // Act & Assert
        var ex = await Should.ThrowAsync<ValidationException>(() => Mediator.Send(command));
        ex.Message.ShouldBe(expectedError);
    }

    [Fact]
    public async Task CreateBudget_WhenInitialAllocationsDoNotAddUp_ShouldThrowDomainExceptionAndCreateNothing()
    {
        // Arrange
        var userId = await MockAuthenticatedUserAsync();
        var command = BudgetWithInitialBalances([new("Food", new(60, "EUR"))]);

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(command));
        ex.Message.ShouldBe("Initial allocations in EUR must add up to 100 (got 60).");
        (await DbContext.Budgets.AnyAsync(x => x.OwnerId == userId)).ShouldBeFalse();
    }

    private Task<Budget> GetBudgetAsync(Guid id)
        => DbContext.Budgets
            .AsNoTracking()
            .AsSplitQuery()
            .Include(x => x.Funds)
            .Include(x => x.Accounts).ThenInclude(x => x.Transactions)
            .SingleAsync(x => x.Id == id);

    private Task<List<Allocation>> GetAllocationsAsync(Guid budgetId)
        => DbContext.Allocations
            .AsNoTracking()
            .Include(x => x.Steps)
            .Include(x => x.Transactions)
            .Where(x => x.BudgetId == budgetId)
            .ToListAsync();
}
