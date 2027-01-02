using BudgetManager.Application.Commands;
using BudgetManager.Application.Configuration;
using BudgetManager.Application.Models;
using BudgetManager.Application.Queries;
using BudgetManager.Common;
using BudgetManager.Domain;
using BudgetManager.Domain.Models;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class ClosedBudgetTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private const string ClosedMessage = "This operation is not allowed on a closed budget.";

    private static readonly DateTimeOffset Date = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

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
        Guid Allocation,
        Guid Template,
        Guid Position,
        Guid ClosedPosition,
        Guid OtherBudget,
        Guid OtherAccount);

    private static readonly Dictionary<string, Func<Seed, IMediator, Task>> WriteCommandSenders = new()
    {
        [nameof(CreateAccountCommand)] = (s, m) => m.Send(new CreateAccountCommand(s.Budget, new(0, "EUR"), "Savings")),
        [nameof(UpdateAccountCommand)] = (s, m) => m.Send(new UpdateAccountCommand(s.Cash, "Cash")),
        [nameof(MoveAccountCommand)] = (s, m) => m.Send(new MoveAccountCommand(s.Cash, 0)),
        [nameof(UpdateInitialBalanceCommand)] = (s, m) => m.Send(new UpdateInitialBalanceCommand(s.InitialBalance, s.Cash, new(10, "EUR"), null)),
        [nameof(CreateFundCommand)] = (s, m) => m.Send(new CreateFundCommand(s.Budget, "Savings")),
        [nameof(UpdateFundCommand)] = (s, m) => m.Send(new UpdateFundCommand(s.Rent, "Rent")),
        [nameof(MoveFundCommand)] = (s, m) => m.Send(new MoveFundCommand(s.Rent, 0)),
        [nameof(DeleteFundCommand)] = (s, m) => m.Send(new DeleteFundCommand(s.Rent)),
        [nameof(CreateExpenseCommand)] = (s, m) => m.Send(new CreateExpenseCommand(new(-5, "EUR"), s.Cash, s.Food, Date, null)),
        [nameof(UpdateExpenseCommand)] = (s, m) => m.Send(new UpdateExpenseCommand(s.Expense, s.Cash, s.Food, new(-5, "EUR"), Date, null)),
        [nameof(CreateIncomeCommand)] = (s, m) => m.Send(new CreateIncomeCommand(new(10, "EUR"), s.Cash, [], Date, null)),
        [nameof(UpdateIncomeCommand)] = (s, m) => m.Send(new UpdateIncomeCommand(s.Income, s.Cash, new(10, "EUR"), Date, null, null)),
        [nameof(DeleteAccountTransactionCommand)] = (s, m) => m.Send(new DeleteAccountTransactionCommand(s.Cash, s.Expense)),
        [nameof(CreateAccountTransferCommand)] = (s, m) => m.Send(new CreateAccountTransferCommand(s.Cash, s.Bank, new(1, "EUR"), Date, null)),
        [nameof(UpdateAccountTransferCommand)] = (s, m) => m.Send(new UpdateAccountTransferCommand(s.Transfer, s.Cash, s.Bank, new(1, "EUR"), Date, null)),
        [nameof(DeleteAccountTransferCommand)] = (s, m) => m.Send(new DeleteAccountTransferCommand(s.Cash, s.Transfer)),
        [nameof(CreateCurrencyExchangeCommand)] = (s, m) => m.Send(new CreateCurrencyExchangeCommand(s.Cash, null, new(9, "EUR"), new(10, "USD"), Date, null)),
        [nameof(UpdateCurrencyExchangeCommand)] = (s, m) => m.Send(new UpdateCurrencyExchangeCommand(s.Exchange, s.Cash, null, new(9, "EUR"), new(10, "USD"), Date, null)),
        [nameof(CreateAllocationCommand)] = (s, m) => m.Send(new CreateAllocationCommand(s.Budget, 1, "EUR", StepsOf(new FundAmount(s.Food, 1)), Date)),
        [nameof(UpdateAllocationCommand)] = (s, m) => m.Send(new UpdateAllocationCommand(s.Allocation, "EUR", 5, StepsOf(new FundAmount(s.Food, 5)), Date)),
        [nameof(DeleteAllocationCommand)] = (s, m) => m.Send(new DeleteAllocationCommand(s.Budget, s.Allocation)),
        [nameof(CreateAllocationTemplateCommand)] = (s, m) => m.Send(new CreateAllocationTemplateCommand(s.Budget, "Bonus", StepsOf(new FundAmount(s.Food, 100)))),
        [nameof(UpdateAllocationTemplateCommand)] = (s, m) => m.Send(new UpdateAllocationTemplateCommand(s.Template, "Salary", StepsOf(new FundAmount(s.Food, 100)))),
        [nameof(DeleteAllocationTemplateCommand)] = (s, m) => m.Send(new DeleteAllocationTemplateCommand(s.Budget, s.Template)),
        [nameof(UpdateBudgetCommand)] = (s, m) => m.Send(new UpdateBudgetCommand(s.Budget, "Renamed")),
        [nameof(DeleteBudgetCommand)] = (s, m) => m.Send(new DeleteBudgetCommand(s.Budget)),
        [nameof(CloseBudgetCommand)] = (s, m) => m.Send(new CloseBudgetCommand(s.Budget, "Again", [new("Food")])),
        [nameof(CreatePositionCommand)] = (s, m) => m.Send(new CreatePositionCommand(s.Cash, s.Food, "Shares", Date, new(1, "EUR"))),
        [nameof(UpdatePositionCommand)] = (s, m) => m.Send(new UpdatePositionCommand(s.Position, s.Cash, s.Food, "Bond", Date, new(1, "EUR"))),
        [nameof(ClosePositionCommand)] = (s, m) => m.Send(new ClosePositionCommand(s.Position, Date, 2)),
        [nameof(ReopenPositionCommand)] = (s, m) => m.Send(new ReopenPositionCommand(s.ClosedPosition)),
        [nameof(DeletePositionCommand)] = (s, m) => m.Send(new DeletePositionCommand(s.Position)),
    };

    /// <summary>
    /// The commands that name a parent which they do not compare with the row they change.
    /// </summary>
    private static readonly Dictionary<string, Func<Seed, IMediator, Task>> UncomparedParentSenders = new()
    {
        [nameof(UpdateInitialBalanceCommand)] = (s, m) => m.Send(new UpdateInitialBalanceCommand(s.InitialBalance, s.OtherAccount, new(10, "EUR"), null)),
        [nameof(DeleteAccountTransactionCommand)] = (s, m) => m.Send(new DeleteAccountTransactionCommand(s.OtherAccount, s.Expense)),
        [nameof(DeleteAccountTransferCommand)] = (s, m) => m.Send(new DeleteAccountTransferCommand(s.OtherAccount, s.Transfer)),
        [nameof(DeleteAllocationCommand)] = (s, m) => m.Send(new DeleteAllocationCommand(s.OtherBudget, s.Allocation)),
        [nameof(DeleteAllocationTemplateCommand)] = (s, m) => m.Send(new DeleteAllocationTemplateCommand(s.OtherBudget, s.Template)),
    };

    private static readonly string[] CommandsNotWritingToExistingBudget =
    [
        nameof(CreateBudgetCommand),
        nameof(CreateUserCommand),
        nameof(DeleteUserCommand),
        nameof(ImportUserDataCommand),
        nameof(UpdateUserPreferencesCommand),
        nameof(UpdateDashboardCommand),
        nameof(LoginCommand),
        nameof(LogoutCommand),
        nameof(StartDemoCommand),
        nameof(SwitchDemoUserCommand),
        nameof(DeleteExpiredDemosCommand),
    ];

    public static TheoryData<string> WriteCommands => [.. WriteCommandSenders.Keys];

    public static TheoryData<string> UncomparedParentCommands => [.. UncomparedParentSenders.Keys];

    [Theory]
    [MemberData(nameof(WriteCommands))]
    public async Task Command_WhenBudgetIsClosed_ShouldThrowDomainException(string command)
    {
        // Arrange
        var seed = await SeedClosedBudgetWithHistoryAsync();

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => WriteCommandSenders[command](seed, Mediator));
        ex.Message.ShouldBe(ClosedMessage);
    }

    [Theory]
    [MemberData(nameof(UncomparedParentCommands))]
    public async Task Command_WhenParentIsAnotherOpenBudget_ShouldThrowDomainException(string command)
    {
        // Arrange
        var seed = await SeedClosedBudgetWithHistoryAsync();

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => UncomparedParentSenders[command](seed, Mediator));
        ex.Message.ShouldBe(ClosedMessage);
    }

    [Fact]
    public void Commands_WhenCommandIsNeitherListedNorExcluded_ShouldFail()
    {
        // Arrange
        var commands = typeof(IAssemblyMarker).Assembly.GetTypes()
            .Where(x => x.Namespace == typeof(CloseBudgetCommand).Namespace && IsRequest(x))
            .Select(x => x.Name);

        // Act
        var unlisted = commands.Except(WriteCommandSenders.Keys).Except(CommandsNotWritingToExistingBudget);

        // Assert
        unlisted.ShouldBeEmpty();
    }

    private async Task<Seed> SeedClosedBudgetWithHistoryAsync()
    {
        await MockAuthenticatedUserAsync();
        var budgetId = await Mediator.Send(new CreateBudgetCommand(
            "Budget",
            [new("Food"), new("Rent")],
            [new(new(10, "EUR"), "Cash"), new(new(0, "EUR"), "Bank")],
            [new("Food", new(10, "EUR"))]));
        var budget = await Mediator.Send(new GetBudgetQuery(budgetId));
        var cash = budget.Accounts.Single(x => x.Name == "Cash").Id;
        var bank = budget.Accounts.Single(x => x.Name == "Bank").Id;
        var food = FundId(budget, "Food");
        var seed = new Seed(
            budgetId,
            cash,
            bank,
            food,
            FundId(budget, "Rent"),
            await InitialBalanceIdAsync(cash),
            await SeedIncomeAsync(cash, amounts: new FundAmount(food, 100)),
            await SeedExpenseAsync(cash, food, 20),
            await Mediator.Send(new CreateAccountTransferCommand(cash, bank, new(10, "EUR"), Date, null)),
            await Mediator.Send(new CreateCurrencyExchangeCommand(cash, null, new(90, "EUR"), new(100, "USD"), Date, null)),
            await SeedAllocationAsync(budgetId, "EUR", Date, new FundAmount(food, 5)),
            await SeedTemplateAsync(budgetId, "Salary", StepsOf(new FundAmount(food, 100))),
            await SeedPositionAsync(cash, food, 1),
            await SeedPositionAsync(cash, food, 1),
            (await SeedBudgetAsync("Food")).Id,
            (await SeedBudgetAsync("Food")).Accounts.Single().Id);

        await ClosePositionAsync(seed.ClosedPosition, 2);

        var balance = (await Mediator.Send(new GetBudgetQuery(budgetId))).Balance;
        await Mediator.Send(new CloseBudgetCommand(
            budgetId,
            "Next",
            [new("Food", food)],
            [.. balance.Where(x => x.Value > 0).Select(x => new InitialFundAmountDTO("Food", new(x.Value, x.Key)))]));
        return seed;
    }

    private static bool IsRequest(Type type)
        => !type.IsAbstract
        && !type.IsInterface
        && type.GetInterfaces().Any(x => x == typeof(IRequest) || (x.IsGenericType && x.GetGenericTypeDefinition() == typeof(IRequest<>)));
}
