using BudgetManager.Application.Commands;
using BudgetManager.Application.Queries;
using BudgetManager.Common;
using BudgetManager.Domain;
using BudgetManager.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class PositionCoverageTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private const string AccountShort = "Account Cash must keep at least 340.00 EUR for its open investments.";
    private const string FundShort = "Fund Food must keep at least 440.00 EUR for its open investments.";

    private sealed record Seed(
        Guid Budget,
        Guid Cash,
        Guid Bank,
        Guid Food,
        Guid Rent,
        Guid InitialBalance,
        Guid Income,
        Guid Expense,
        Guid Transfer,
        Guid Exchange,
        Guid Allocation);

    /* Every write takes something from "Cash" or from "Food". */
    private static readonly Dictionary<string, Func<Seed, IMediator, Task>> Writes = new()
    {
        [nameof(CreateExpenseCommand)] = (s, m) => m.Send(new CreateExpenseCommand(new(-1, "EUR"), s.Cash, s.Food, PositionDate, null)),
        [nameof(UpdateExpenseCommand)] = (s, m) => m.Send(new UpdateExpenseCommand(s.Expense, s.Cash, s.Food, new(-11, "EUR"), PositionDate, null)),
        [nameof(CreateAccountTransferCommand)] = (s, m) => m.Send(new CreateAccountTransferCommand(s.Cash, s.Bank, new(1, "EUR"), PositionDate, null)),
        [nameof(UpdateAccountTransferCommand)] = (s, m) => m.Send(new UpdateAccountTransferCommand(s.Transfer, s.Bank, s.Cash, new(99, "EUR"), PositionDate, null)),
        [nameof(DeleteAccountTransferCommand)] = (s, m) => m.Send(new DeleteAccountTransferCommand(s.Bank, s.Transfer)),
        [nameof(CreateCurrencyExchangeCommand)] = (s, m) => m.Send(new CreateCurrencyExchangeCommand(s.Cash, null, new(1, "USD"), new(1, "EUR"), PositionDate, null)),
        [nameof(UpdateCurrencyExchangeCommand)] = (s, m) => m.Send(new UpdateCurrencyExchangeCommand(s.Exchange, s.Bank, s.Cash, new(49, "EUR"), new(10, "USD"), PositionDate, null)),
        [nameof(CreateAllocationCommand)] = (s, m) => m.Send(new CreateAllocationCommand(s.Budget, 0, "EUR", StepsOf(new(s.Food, -1), new(s.Rent, 1)))),
        [nameof(UpdateAllocationCommand)] = (s, m) => m.Send(new UpdateAllocationCommand(s.Allocation, "EUR", 49, StepsOf(new FundAmount(s.Food, 49)), PositionDate)),
        [nameof(DeleteAllocationCommand)] = (s, m) => m.Send(new DeleteAllocationCommand(s.Budget, s.Allocation)),
        [nameof(UpdateIncomeCommand)] = (s, m) => m.Send(new UpdateIncomeCommand(s.Income, s.Cash, new(99, "EUR"), PositionDate, null, null)),
        [nameof(UpdateInitialBalanceCommand)] = (s, m) => m.Send(new UpdateInitialBalanceCommand(s.InitialBalance, s.Cash, new(99, "EUR"), null)),
        [nameof(DeleteAccountTransactionCommand)] = (s, m) => m.Send(new DeleteAccountTransactionCommand(s.Cash, s.Income)),
    };

    [Theory]
    [InlineData(nameof(CreateExpenseCommand), AccountShort)]
    [InlineData(nameof(UpdateExpenseCommand), AccountShort)]
    [InlineData(nameof(CreateAccountTransferCommand), AccountShort)]
    [InlineData(nameof(UpdateAccountTransferCommand), AccountShort)]
    [InlineData(nameof(DeleteAccountTransferCommand), AccountShort)]
    [InlineData(nameof(CreateCurrencyExchangeCommand), AccountShort)]
    [InlineData(nameof(UpdateCurrencyExchangeCommand), AccountShort)]
    [InlineData(nameof(CreateAllocationCommand), FundShort)]
    [InlineData(nameof(UpdateAllocationCommand), FundShort)]
    [InlineData(nameof(DeleteAllocationCommand), FundShort)]
    [InlineData(nameof(UpdateIncomeCommand), AccountShort)]
    [InlineData(nameof(UpdateInitialBalanceCommand), AccountShort)]
    [InlineData(nameof(DeleteAccountTransactionCommand), AccountShort)]
    public async Task Write_WhenItTakesInvestedMoney_ShouldThrowDomainException_And_ChangeNothing(string command, string message)
    {
        // Arrange
        var seed = await SeedAsync();
        await SeedPositionAsync(seed.Cash, seed.Food, 340);
        await SeedPositionAsync(seed.Bank, seed.Food, 100);
        var before = await BalancesAsync(seed.Budget);

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Writes[command](seed, Mediator));
        ex.Message.ShouldBe(message);
        (await BalancesAsync(seed.Budget)).ShouldBe(before);
    }

    [Theory]
    [InlineData(nameof(CreateExpenseCommand))]
    [InlineData(nameof(UpdateExpenseCommand))]
    [InlineData(nameof(CreateAccountTransferCommand))]
    [InlineData(nameof(UpdateAccountTransferCommand))]
    [InlineData(nameof(DeleteAccountTransferCommand))]
    [InlineData(nameof(CreateCurrencyExchangeCommand))]
    [InlineData(nameof(UpdateCurrencyExchangeCommand))]
    [InlineData(nameof(CreateAllocationCommand))]
    [InlineData(nameof(UpdateAllocationCommand))]
    [InlineData(nameof(DeleteAllocationCommand))]
    [InlineData(nameof(UpdateIncomeCommand))]
    [InlineData(nameof(UpdateInitialBalanceCommand))]
    [InlineData(nameof(DeleteAccountTransactionCommand))]
    public async Task Write_WhenThereIsNoOpenPosition_ShouldChangeTheBalances(string command)
    {
        // Arrange
        var seed = await SeedAsync();
        var before = await BalancesAsync(seed.Budget);

        // Act
        await Writes[command](seed, Mediator);

        // Assert
        (await BalancesAsync(seed.Budget)).ShouldNotBe(before);
    }

    [Fact]
    public async Task CreateExpense_WhenItEmptiesAnInvestedAccount_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (budget, _) = await SeedBudgetWithPositionAsync();

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => SeedExpenseAsync(budget.Accounts.Single().Id, FundId(budget, "Food"), 200));
        ex.Message.ShouldBe("Account Cash must keep at least 100.00 EUR for its open investments.");
    }

    [Fact]
    public async Task CreatePosition_WhenAccountHoldsLess_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedFundedBudgetAsync();

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => SeedPositionAsync(budget.Accounts.Single().Id, FundId(budget, "Food"), 201));
        ex.Message.ShouldBe("Account Cash must keep at least 201.00 EUR for its open investments.");
    }

    [Fact]
    public async Task UpdatePosition_WhenFundHoldsLess_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (budget, id) = await SeedBudgetWithPositionAsync();

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(new UpdatePositionCommand(
            id, budget.Accounts.Single().Id, FundId(budget, "Rent"), "Bond", PositionDate, new(100, "EUR"))));
        ex.Message.ShouldBe("Fund Rent must keep at least 100.00 EUR for its open investments.");
    }

    [Theory]
    [InlineData(nameof(ReopenPositionCommand))]
    [InlineData(nameof(DeletePositionCommand))]
    public async Task ClosedPosition_WhenItsGainIsSpent_ShouldNotBeReopenedOrDeleted(string command)
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (budget, _) = await SeedBudgetWithPositionAsync();
        var cash = budget.Accounts.Single().Id;
        var food = FundId(budget, "Food");
        var closed = await SeedPositionAsync(cash, food);
        await ClosePositionAsync(closed, 130);
        await SeedExpenseAsync(cash, food, 130);

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => command == nameof(ReopenPositionCommand)
            ? Mediator.Send(new ReopenPositionCommand(closed))
            : Mediator.Send(new DeletePositionCommand(closed)));
        ex.Message.ShouldStartWith("Account Cash must keep at least");
    }

    /// <summary>
    /// "Cash" holds 340 EUR and "Food" 440 EUR; "Bank" holds 100 EUR.
    /// </summary>
    private async Task<Seed> SeedAsync()
    {
        await MockAuthenticatedUserAsync();
        var budgetId = await Mediator.Send(new CreateBudgetCommand(
            "Budget",
            [new("Food"), new("Rent")],
            [new(new(100, "EUR"), "Cash"), new(new(200, "EUR"), "Bank")],
            [new("Food", new(300, "EUR"))]));
        var budget = await Mediator.Send(new GetBudgetQuery(budgetId));
        var cash = budget.Accounts.Single(x => x.Name == "Cash").Id;
        var bank = budget.Accounts.Single(x => x.Name == "Bank").Id;
        var food = FundId(budget, "Food");
        return new Seed(
            budgetId,
            cash,
            bank,
            food,
            FundId(budget, "Rent"),
            await InitialBalanceIdAsync(cash),
            await SeedIncomeAsync(cash, PositionDate, new FundAmount(food, 100)),
            await SeedExpenseAsync(cash, food, 10),
            await Mediator.Send(new CreateAccountTransferCommand(bank, cash, new(100, "EUR"), PositionDate, null)),
            await Mediator.Send(new CreateCurrencyExchangeCommand(bank, cash, new(50, "EUR"), new(10, "USD"), PositionDate, null)),
            await SeedAllocationAsync(budgetId, "EUR", PositionDate, new FundAmount(food, 50)));
    }

    private async Task<string[]> BalancesAsync(Guid budgetId)
    {
        var budget = await Mediator.Send(new GetBudgetQuery(budgetId));
        return [.. budget.Accounts.Select(x => (x.Name, x.Balance))
            .Concat(budget.Funds.Select(x => (x.Name, x.Balance)))
            .SelectMany(x => x.Balance.OrderBy(b => b.Key, StringComparer.Ordinal).Select(b => FormattableString.Invariant($"{x.Name} {b.Value:0.00} {b.Key}")))];
    }
}
