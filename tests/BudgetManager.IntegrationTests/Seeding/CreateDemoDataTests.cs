using BudgetManager.Application.Models;
using BudgetManager.Application.Queries;
using BudgetManager.Common;
using BudgetManager.Domain;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Enums;
using BudgetManager.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace BudgetManager.IntegrationTests.Seeding;

public class CreateDemoDataTests(DemoDataFixture fixture) : IClassFixture<DemoDataFixture>
{
    [Fact]
    public async Task CreateDemoData_WhenSeeded_ShouldCreateDataOnlyForTheCurrentUser()
    {
        // Arrange
        await using var scope = fixture.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        // Act
        var owners = await dbContext.Ledgers.Select(x => x.OwnerId).Distinct().ToListAsync();

        // Assert
        owners.ShouldBe([fixture.UserId]);
    }

    [Fact]
    public async Task CreateDemoData_WhenSeeded_ShouldCreatePersonalAndBusinessLedgers()
    {
        // Arrange
        await using var scope = fixture.Services.CreateAsyncScope();

        // Act
        var ledgers = await scope.ServiceProvider.GetRequiredService<IMediator>().Send(new GetLedgersQuery());

        // Assert
        ledgers.Select(x => x.Name).ShouldBe(["Business", "Personal"]);
    }

    [Theory]
    [InlineData("Personal", new[] { "Goals", "Household", "Lifestyle" })]
    [InlineData("Business", new[] { "Growth", "Operations", "Taxes" })]
    public async Task CreateDemoData_WhenSeeded_ShouldCreateThreeBudgetsInEveryLedger(string ledgerName, string[] budgets)
    {
        // Arrange
        await using var scope = fixture.Services.CreateAsyncScope();
        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
        var ledgerId = (await mediator.Send(new GetLedgersQuery())).Single(x => x.Name == ledgerName).Id;

        // Act
        var ledger = await mediator.Send(new GetLedgerQuery(ledgerId));

        // Assert
        ledger.Budgets.Select(x => x.Name).Order().ShouldBe(budgets);
    }

    [Fact]
    public async Task CreateDemoData_WhenSeeded_ShouldUseOnlyEur()
    {
        // Arrange
        await using var scope = fixture.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        // Act
        var currencies = await dbContext.AccountTransactions.Select(x => x.Value.Currency).Distinct().ToListAsync();

        // Assert
        currencies.ShouldBe(["EUR"]);
    }

    [Fact]
    public async Task CreateDemoData_WhenSeeded_ShouldCreateHistoryOfEveryKind()
    {
        // Arrange
        var feed = await PersonalFeedAsync();

        // Assert
        feed.Select(x => x.Type).Distinct()
            .ShouldBe(Enum.GetValues<FeedItemType>().Where(x => x != FeedItemType.Exchange), ignoreOrder: true);
    }

    [Fact]
    public async Task CreateDemoData_WhenSeeded_ShouldCreateAllocatedAndUnallocatedIncome()
    {
        // Arrange
        var feed = await PersonalFeedAsync();

        // Assert
        feed.ShouldContain(x => x.Type == FeedItemType.Income && !x.IsInitialBalance && x.Allocations.Any());
        feed.ShouldContain(x => x.Type == FeedItemType.Income && !x.IsInitialBalance && !x.Allocations.Any());
    }

    [Fact]
    public async Task CreateDemoData_WhenSeeded_ShouldEndEveryTemplateWithTheRest()
    {
        // Arrange
        await using var scope = fixture.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        // Act
        var budgetLines = await dbContext.AllocationTemplateLines.ToListAsync();
        var ledgerLines = await dbContext.LedgerAllocationTemplateLines.ToListAsync();

        // Assert
        budgetLines.GroupBy(x => x.AllocationTemplateId).ShouldAllBe(x => x.OrderBy(l => l.Sequence).Last() is RemainderAllocationTemplateLine);
        ledgerLines.GroupBy(x => x.LedgerAllocationTemplateId).ShouldAllBe(x => x.OrderBy(l => l.Sequence).Last().Type == AllocationType.Remainder);
    }

    [Fact]
    public async Task CreateDemoData_WhenSeeded_ShouldPayExpensesFromFunds()
    {
        // Arrange
        var feed = await PersonalFeedAsync();

        // Assert
        feed.ShouldContain(x => x.Type == FeedItemType.Expense && x.FundId != null);
    }

    [Fact]
    public async Task CreateDemoData_WhenSeeded_ShouldNotDateAnythingInTheFuture()
    {
        // Arrange
        var feed = await PersonalFeedAsync();

        // Assert
        feed.ShouldAllBe(x => x.Date <= DateTimeOffset.UtcNow);
    }

    private async Task<IReadOnlyList<FeedItemDTO>> PersonalFeedAsync()
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
        var personal = (await mediator.Send(new GetLedgersQuery())).Single(x => x.Name == "Personal");

        var items = new List<FeedItemDTO>();
        LedgerFeedPageDTO page;
        do
        {
            page = await mediator.Send(new GetLedgerFeedQuery(personal.Id, new() { Limit = Constants.MaxFeedLimit, Offset = items.Count }));
            items.AddRange(page.Items);
        }
        while (page.Items.Count > 0 && items.Count < page.Total);

        return items;
    }
}
