using BudgetManager.Application.Commands;
using BudgetManager.Application.Models;
using BudgetManager.Application.Queries;
using BudgetManager.Common;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Enums;
using BudgetManager.Domain.Models;
using BudgetManager.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit.Abstractions;
using Xunit.Microsoft.DependencyInjection.Abstracts;

namespace BudgetManager.IntegrationTests.Application;

public abstract class BaseTest(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : TestBed<ApplicationFixture>(testOutputHelper, fixture)
{
    protected ApplicationDbContext DbContext => _fixture.GetService<ApplicationDbContext>(_testOutputHelper)
      ?? throw new InvalidOperationException($"{nameof(ApplicationDbContext)} is not registered in the service collection.");

    protected IMediator Mediator
    {
        get
        {
            // The app gives every request its own context; the tests share one, so entities tracked by an earlier request would hide a missing include.
            DbContext.ChangeTracker.Clear();
            return _fixture.GetService<IMediator>(_testOutputHelper)
                ?? throw new InvalidOperationException($"{nameof(IMediator)} is not registered in the service collection.");
        }
    }

    protected MockCurrentUserService MockCurrentUserService => _fixture.GetService<MockCurrentUserService>(_testOutputHelper)
      ?? throw new InvalidOperationException($"{nameof(MockCurrentUserService)} is not registered in the service collection.");

    protected async Task<Guid> MockAuthenticatedUserAsync()
    {
        var userId = Guid.NewGuid();
        MockCurrentUserService.MockUserId = userId.ToString();
        DbContext.Add(new User
        {
            Id = userId,
            Name = "Test User",
            Email = $"test{Guid.NewGuid()}@email.com",
            HashedPassword = "Test Hashed Password"
        });
        await DbContext.SaveChangesAsync();
        return userId;
    }

    /// <summary>
    /// Starts a demo from the shipped file and signs in as its first user.
    /// </summary>
    protected async Task<SessionDTO> StartDemoAsync()
    {
        MockUnauthenticatedUser();
        var session = await Mediator.Send(new StartDemoCommand("en"));
        MockCurrentUserService.SignInAs(session.UserId);
        return session;
    }

    protected async Task<Guid[]> DemoUserIdsAsync(Guid demoUserId)
    {
        var demoId = await DbContext.DemoUsers.AsNoTracking().Where(x => x.UserId == demoUserId).Select(x => x.DemoId).SingleAsync();
        return await DbContext.DemoUsers.AsNoTracking().Where(x => x.DemoId == demoId).OrderBy(x => x.Sequence).Select(x => x.UserId).ToArrayAsync();
    }

    protected void MockUnauthenticatedUser()
    {
        MockCurrentUserService.MockUserId = null;
    }

    /// <summary>
    /// A budget of the current user with a "Cash" account (empty initial balance) and the given funds.
    /// </summary>
    protected async Task<BudgetDTO> SeedBudgetAsync(params string[] fundNames)
    {
        var budgetId = await Mediator.Send(new CreateBudgetCommand(
            $"Budget {Guid.NewGuid()}",
            [.. (fundNames.Length == 0 ? ["Food", "Rent"] : fundNames).Select(x => new CreateFundDTO(x))],
            [new CreateAccountDTO(new(0, "EUR"), "Cash")]));

        return await Mediator.Send(new GetBudgetQuery(budgetId));
    }

    /// <summary>
    /// A budget as of <see cref="SeedBudgetAsync"/> with 100 EUR in "Cash", all of it allocated to "Food" by the initial allocation.
    /// </summary>
    protected async Task<(BudgetDTO Budget, Guid AllocationId)> SeedBudgetWithInitialAllocationAsync()
    {
        var budgetId = await Mediator.Send(new CreateBudgetCommand(
            $"Budget {Guid.NewGuid()}",
            [new CreateFundDTO("Food"), new CreateFundDTO("Rent")],
            [new CreateAccountDTO(new(100, "EUR"), "Cash")],
            [new InitialFundAmountDTO("Food", new(100, "EUR"))]));

        var allocation = await DbContext.Allocations.AsNoTracking().SingleAsync(x => x.BudgetId == budgetId);
        return (await Mediator.Send(new GetBudgetQuery(budgetId)), allocation.Id);
    }

    protected async Task<Guid> SeedAccountAsync(Guid budgetId, decimal initialBalance = 0, bool isArchived = false)
    {
        var name = $"Account {Guid.NewGuid()}";
        var accountId = await Mediator.Send(new CreateAccountCommand(budgetId, new Money(initialBalance, "EUR"), name));
        if (isArchived)
        {
            await Mediator.Send(new UpdateAccountCommand(accountId, name, IsArchived: true));
        }
        return accountId;
    }

    protected async Task<Guid> SeedInitialBalanceAsync(Guid accountId, Money value)
    {
        var account = await DbContext.Accounts.SingleAsync(x => x.Id == accountId);
        var initialBalance = AccountTransaction.RestoreInitialBalance(account, value, null);
        DbContext.Add(initialBalance);
        await DbContext.SaveChangesAsync();
        return initialBalance.Id;
    }

    protected async Task<Guid> InitialBalanceIdAsync(Guid accountId)
        => (await DbContext.AccountTransactions.AsNoTracking().SingleAsync(x => x.AccountId == accountId && x.IsInitial)).Id;

    protected Task ArchiveFundAsync(BudgetDTO budget, string fund)
        => Mediator.Send(new UpdateFundCommand(FundId(budget, fund), fund, IsArchived: true));

    protected Task<Guid> SeedExpenseAsync(Guid accountId, Guid fundId, decimal amount, DateTimeOffset? date = null)
        => Mediator.Send(new CreateExpenseCommand(new Money(-amount, "EUR"), accountId, fundId, date ?? DateTimeOffset.UtcNow, "Expense"));

    protected Task<Guid> SeedIncomeAsync(Guid accountId, DateTimeOffset? date = null, params FundAmount[] amounts)
        => Mediator.Send(new CreateIncomeCommand(new Money(amounts.Sum(x => x.Amount), "EUR"), accountId, StepsOf(amounts), date ?? DateTimeOffset.UtcNow, "Income"));

    protected Task<Guid> SeedAllocationAsync(Guid budgetId, string currency, DateTimeOffset date, params FundAmount[] amounts)
        => Mediator.Send(new CreateAllocationCommand(budgetId, amounts.Sum(x => x.Amount), currency, StepsOf(amounts), date));

    protected Task<Guid> SeedTemplateAsync(Guid budgetId, string name, params AllocationStepDTO[] steps)
        => Mediator.Send(new CreateAllocationTemplateCommand(budgetId, name, steps));

    protected static readonly DateTimeOffset PositionDate = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    protected Task<Guid> SeedPositionAsync(Guid accountId, Guid fundId, decimal openingValue = 100, string name = "Bond")
        => Mediator.Send(new CreatePositionCommand(accountId, fundId, name, PositionDate, new Money(openingValue, "EUR")));

    protected Task<Guid> SeedPayoutAsync(Guid accountId, Guid positionId)
        => Mediator.Send(new CreateIncomeCommand(new(5, "EUR"), accountId, [], PositionDate.AddDays(30), "Income", positionId));

    protected Task ClosePositionAsync(Guid positionId, decimal value)
        => Mediator.Send(new ClosePositionCommand(positionId, PositionDate.AddDays(365), value));

    protected Task<Position> GetPositionAsync(Guid positionId)
        => DbContext.Positions.AsNoTracking().SingleAsync(x => x.Id == positionId);

    protected Task<AccountTransaction> GetTransactionAsync(Guid id)
        => DbContext.AccountTransactions.AsNoTracking().SingleAsync(x => x.Id == id);

    /// <summary>
    /// A budget with the funds "Food" and "Rent" and 200 EUR in "Cash", all of it allocated to "Food" by the initial allocation.
    /// </summary>
    protected async Task<BudgetDTO> SeedFundedBudgetAsync()
    {
        var budgetId = await Mediator.Send(new CreateBudgetCommand(
            $"Budget {Guid.NewGuid()}",
            [new CreateFundDTO("Food"), new CreateFundDTO("Rent")],
            [new CreateAccountDTO(new(200, "EUR"), "Cash")],
            [new InitialFundAmountDTO("Food", new(200, "EUR"))]));

        return await Mediator.Send(new GetBudgetQuery(budgetId));
    }

    /// <summary>
    /// A budget as of <see cref="SeedFundedBudgetAsync"/> with a position of 100 EUR of "Food" in "Cash".
    /// </summary>
    protected async Task<(BudgetDTO Budget, Guid PositionId)> SeedBudgetWithPositionAsync()
    {
        var budget = await SeedFundedBudgetAsync();
        return (budget, await SeedPositionAsync(budget.Accounts.Single().Id, FundId(budget, "Food")));
    }

    protected sealed record RowCounts(
        int Budgets = 0,
        int Accounts = 0,
        int AccountTransactions = 0,
        int AccountTransfers = 0,
        int Funds = 0,
        int FundTransactions = 0,
        int Allocations = 0,
        int AllocationSteps = 0,
        int AllocationTemplates = 0,
        int AllocationTemplateSteps = 0);

    /// <summary>
    /// A budget of the current user with a row in every table that belongs to a budget but Positions; returns its id.
    /// </summary>
    protected async Task<Guid> SeedDataAsync()
    {
        var budgetId = await Mediator.Send(new CreateBudgetCommand(
            "Budget",
            [new("Food")],
            [new(new(10, "EUR"), "Cash"), new(new(0, "EUR"), "Bank")],
            [new("Food", new(10, "EUR"))]));
        var budget = await Mediator.Send(new GetBudgetQuery(budgetId));
        var cash = budget.Accounts.Single(x => x.Name == "Cash").Id;
        var bank = budget.Accounts.Single(x => x.Name == "Bank").Id;
        var food = FundId(budget, "Food");
        await SeedIncomeAsync(cash, amounts: new FundAmount(food, 100));
        await SeedExpenseAsync(cash, food, 20);
        await SeedAllocationAsync(budgetId, "EUR", DateTimeOffset.UtcNow, new FundAmount(food, 5));
        await SeedTemplateAsync(budgetId, "Salary", StepsOf(new FundAmount(food, 100)));
        await Mediator.Send(new CreateAccountTransferCommand(cash, bank, new(10, "EUR"), DateTimeOffset.UtcNow, "Transfer"));
        return budgetId;
    }

    /// <summary>
    /// A budget of the current user with nothing to allocate, closed into a successor; returns both ids.
    /// </summary>
    protected async Task<(Guid Closed, Guid Successor)> SeedClosedBudgetAsync()
    {
        var budget = await SeedBudgetAsync("Food");
        return (budget.Id, await Mediator.Send(new CloseBudgetCommand(budget.Id, "Successor", [new("Food")])));
    }

    protected async Task<RowCounts> CountRowsAsync(Guid budgetId) => new(
        await DbContext.Budgets.CountAsync(x => x.Id == budgetId),
        await DbContext.Accounts.CountAsync(x => x.BudgetId == budgetId),
        await DbContext.AccountTransactions.CountAsync(x => x.Account.BudgetId == budgetId),
        await DbContext.AccountTransfers.CountAsync(x => x.Expense.Account.BudgetId == budgetId),
        await DbContext.Funds.CountAsync(x => x.BudgetId == budgetId),
        await DbContext.FundTransactions.CountAsync(x => x.Allocation.BudgetId == budgetId),
        await DbContext.Allocations.CountAsync(x => x.BudgetId == budgetId),
        await DbContext.AllocationSteps.CountAsync(x => x.Allocation.BudgetId == budgetId),
        await DbContext.AllocationTemplates.CountAsync(x => x.BudgetId == budgetId),
        await DbContext.AllocationTemplateSteps.CountAsync(x => x.Fund.BudgetId == budgetId));

    /// <summary>
    /// The steps that give every fund exactly its amount when their sum is allocated.
    /// </summary>
    protected static AllocationStepDTO[] StepsOf(params FundAmount[] amounts)
    {
        var steps = amounts.Select((x, i) => new AllocationStepDTO(x.FundId, i, AllocationStepType.Fixed, x.Amount)).ToArray();
        if (amounts.All(x => x.Amount >= 0))
        {
            steps[^1] = steps[^1] with { Type = AllocationStepType.Remainder, Value = null };
        }
        return steps;
    }

    protected async Task<decimal> UnallocatedAsync(Guid budgetId, string currency = "EUR")
    {
        var budget = await Mediator.Send(new GetBudgetQuery(budgetId));
        return budget.Balance.GetValueOrDefault(currency)
            - budget.Funds.Sum(x => x.Balance.GetValueOrDefault(currency));
    }

    protected async Task<decimal> FundBalanceAsync(Guid budgetId, Guid fundId, string currency = "EUR")
        => (await Mediator.Send(new GetBudgetQuery(budgetId))).Funds.Single(x => x.Id == fundId).Balance.GetValueOrDefault(currency);

    protected Task<Allocation?> FindAllocationOfIncomeAsync(Guid incomeId)
        => DbContext.Allocations
            .AsNoTracking()
            .Include(x => x.Steps.OrderBy(s => s.Sequence))
            .Include(x => x.Transactions)
            .SingleOrDefaultAsync(x => x.IncomeId == incomeId);

    protected Task<Allocation> GetAllocationAsync(Guid allocationId)
        => DbContext.Allocations
            .AsNoTracking()
            .Include(x => x.Steps.OrderBy(s => s.Sequence))
            .Include(x => x.Transactions)
            .SingleAsync(x => x.Id == allocationId);

    protected static Guid FundId(BudgetDTO budget, string name)
        => budget.Funds.Single(x => x.Name == name).Id;
}
