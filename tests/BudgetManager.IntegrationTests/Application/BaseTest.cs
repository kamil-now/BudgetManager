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
    /// A ledger of the current user with a "Cash" account (empty initial balance) and a "Budget" with the given funds.
    /// </summary>
    protected async Task<LedgerDTO> SeedLedgerAsync(params string[] fundNames)
    {
        var ledgerId = await Mediator.Send(new CreateLedgerCommand(
            $"Ledger {Guid.NewGuid()}",
            [new CreateBudgetDTO("Budget", [.. (fundNames.Length == 0 ? ["Food", "Rent"] : fundNames).Select(x => new CreateFundDTO(x))])],
            [new CreateAccountDTO(new(0, "EUR"), "Cash")]));

        return await Mediator.Send(new GetLedgerQuery(ledgerId));
    }

    /// <summary>
    /// A ledger as of <see cref="SeedLedgerAsync"/> with 100 EUR in "Cash", all of it allocated to "Food" by the initial allocation.
    /// </summary>
    protected async Task<(LedgerDTO Ledger, Guid AllocationId)> SeedLedgerWithInitialAllocationAsync()
    {
        var ledgerId = await Mediator.Send(new CreateLedgerCommand(
            $"Ledger {Guid.NewGuid()}",
            [new CreateBudgetDTO("Budget", [new CreateFundDTO("Food"), new CreateFundDTO("Rent")])],
            [new CreateAccountDTO(new(100, "EUR"), "Cash")],
            [new InitialFundAmountDTO("Budget", "Food", new(100, "EUR"))]));

        var allocation = await DbContext.Allocations.AsNoTracking().SingleAsync(x => x.LedgerId == ledgerId);
        return (await Mediator.Send(new GetLedgerQuery(ledgerId)), allocation.Id);
    }

    protected async Task<Guid> SeedAccountAsync(Guid ledgerId, decimal initialBalance = 0, bool isArchived = false)
    {
        var name = $"Account {Guid.NewGuid()}";
        var accountId = await Mediator.Send(new CreateAccountCommand(ledgerId, new Money(initialBalance, "EUR"), name));
        if (isArchived)
        {
            await Mediator.Send(new UpdateAccountCommand(accountId, name, IsArchived: true));
        }
        return accountId;
    }

    protected Task ArchiveFundAsync(LedgerDTO ledger, string fund)
    {
        var budget = ledger.Budgets.Single();
        return Mediator.Send(new UpdateBudgetCommand(budget.Id, budget.Name,
            [.. budget.Funds.Select(x => new UpdateFundDTO(x.Id, x.Name, IsArchived: x.Name == fund))]));
    }

    protected Task<Guid> SeedExpenseAsync(Guid accountId, Guid fundId, decimal amount, DateTimeOffset? date = null)
        => Mediator.Send(new CreateExpenseCommand(new Money(-amount, "EUR"), accountId, fundId, date ?? DateTimeOffset.UtcNow, "Expense"));

    protected Task<Guid> SeedIncomeAsync(Guid accountId, DateTimeOffset? date = null, params FundAmount[] amounts)
        => Mediator.Send(new CreateIncomeCommand(new Money(amounts.Sum(x => x.Amount), "EUR"), accountId, StepsOf(amounts), date ?? DateTimeOffset.UtcNow, "Income"));

    protected Task<Guid> SeedAllocationAsync(Guid ledgerId, string currency, DateTimeOffset date, params FundAmount[] amounts)
        => Mediator.Send(new CreateAllocationCommand(ledgerId, amounts.Sum(x => x.Amount), currency, StepsOf(amounts), date));

    protected Task<Guid> SeedTemplateAsync(Guid ledgerId, string name, params AllocationStepDTO[] steps)
        => Mediator.Send(new CreateAllocationTemplateCommand(ledgerId, name, steps));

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

    protected async Task<decimal> UnallocatedAsync(Guid ledgerId, string currency = "EUR")
    {
        var ledger = await Mediator.Send(new GetLedgerQuery(ledgerId));
        return ledger.Balance.GetValueOrDefault(currency)
            - ledger.Budgets.SelectMany(x => x.Funds).Sum(x => x.Balance.GetValueOrDefault(currency));
    }

    protected async Task<decimal> FundBalanceAsync(Guid ledgerId, Guid fundId, string currency = "EUR")
        => (await Mediator.Send(new GetLedgerQuery(ledgerId))).Budgets.SelectMany(x => x.Funds).Single(x => x.Id == fundId).Balance.GetValueOrDefault(currency);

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

    protected static Guid FundId(LedgerDTO ledger, string name)
        => ledger.Budgets.SelectMany(x => x.Funds).Single(x => x.Name == name).Id;
}
