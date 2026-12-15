using BudgetManager.Application.Commands;
using BudgetManager.Application.Models;
using BudgetManager.Application.Queries;
using BudgetManager.Application.Validators;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Models;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class MoveFundTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    [Theory]
    [InlineData(0, new[] { "Food", "Travel" })]
    [InlineData(1, new[] { "Travel", "Food" })]
    public async Task MoveFund_WhenTargetIsAnotherBudgetOfTheLedger_ShouldListTheFundAtTheSequence(int sequence, string[] expected)
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent");
        var target = await CreateBudgetAsync(ledger.Id, "Travel");

        // Act
        await Mediator.Send(new MoveFundCommand(FundId(ledger, "Food"), target, sequence));

        // Assert
        (await Mediator.Send(new GetBudgetQuery(target))).Funds.Select(x => x.Name).ShouldBe(expected);
    }

    [Fact]
    public async Task MoveFund_WhenTargetIsAnotherBudgetOfTheLedger_ShouldRemoveTheFundFromTheSource()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent");
        var target = await CreateBudgetAsync(ledger.Id, "Travel");

        // Act
        await Mediator.Send(new MoveFundCommand(FundId(ledger, "Food"), target, 0));

        // Assert
        (await Mediator.Send(new GetBudgetQuery(ledger.Budgets.Single().Id))).Funds.Select(x => x.Name).ShouldBe(["Rent"]);
    }

    [Fact]
    public async Task MoveFund_WhenFundHoldsMoney_ShouldKeepItsBalance()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent");
        var food = FundId(ledger, "Food");
        var target = await CreateBudgetAsync(ledger.Id, "Travel");
        await Mediator.Send(new CreateAccountTransactionCommand(ledger.Accounts.Single().Id, new(100, "EUR"), DateTimeOffset.UtcNow, "Salary"));
        var allocation = await EntityStore.CreateAsync(Allocation.Create(ledger.Id, "EUR", DateTimeOffset.UtcNow, [new FundAmount(food, 40)]));
        await EntityStore.SaveChangesAsync();

        // Act
        await Mediator.Send(new MoveFundCommand(food, target, 0));

        // Assert
        (await Mediator.Send(new GetBudgetQuery(target))).Funds.Single(x => x.Id == food).Balance.GetValueOrDefault("EUR").ShouldBe(40);
        (await UnallocatedAsync(ledger.Id)).ShouldBe(60);
    }

    [Fact]
    public async Task MoveFund_WhenTargetHasArchivedFunds_ShouldKeepArchivedFundsLast()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent");
        var target = await CreateBudgetAsync(ledger.Id, "Travel", "Old");
        await ArchiveAsync(target, "Old");

        // Act
        await Mediator.Send(new MoveFundCommand(FundId(ledger, "Food"), target, 1));

        // Assert
        (await Mediator.Send(new GetBudgetQuery(target))).Funds.Select(x => x.Name).ShouldBe(["Travel", "Food", "Old"]);
    }

    [Fact]
    public async Task MoveFund_WhenFundIsArchived_ShouldThrowValidationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent");
        var source = ledger.Budgets.Single().Id;
        await ArchiveAsync(source, "Food");
        var target = await CreateBudgetAsync(ledger.Id, "Travel");

        // Act & Assert
        await Should.ThrowAsync<ValidationException>(() => Mediator.Send(new MoveFundCommand(FundId(ledger, "Food"), target, 0)));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    public async Task MoveFund_WhenSequenceIsOutOfRange_ShouldThrowValidationException(int sequence)
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent");
        var target = await CreateBudgetAsync(ledger.Id, "Travel", "Old");
        await ArchiveAsync(target, "Old");

        // Act & Assert
        await Should.ThrowAsync<ValidationException>(() => Mediator.Send(new MoveFundCommand(FundId(ledger, "Food"), target, sequence)));
    }

    [Fact]
    public async Task MoveFund_WhenFundLeavesTheSource_ShouldRenumberTheSourceFundsWithoutGaps()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent", "Bills");
        var target = await CreateBudgetAsync(ledger.Id, "Travel");

        // Act
        await Mediator.Send(new MoveFundCommand(FundId(ledger, "Food"), target, 0));

        // Assert
        var funds = await EntityStore.GetAsync<Fund>(x => x.BudgetId == ledger.Budgets.Single().Id);
        funds.Select(x => x.Sequence).Order().ShouldBe([0, 1]);
    }

    [Fact]
    public async Task MoveFund_WhenTargetIsItsOwnBudget_ShouldListTheFundAtTheSequence()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent", "Bills");
        var budget = ledger.Budgets.Single().Id;

        // Act
        await Mediator.Send(new MoveFundCommand(FundId(ledger, "Food"), budget, 2));

        // Assert
        (await Mediator.Send(new GetBudgetQuery(budget))).Funds.Select(x => x.Name).ShouldBe(["Rent", "Bills", "Food"]);
    }

    [Fact]
    public async Task MoveFund_WhenTargetIsItsOwnBudget_ShouldKeepArchivedFundsLast()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent", "Old");
        var budget = ledger.Budgets.Single().Id;
        await ArchiveAsync(budget, "Old");

        // Act
        await Mediator.Send(new MoveFundCommand(FundId(ledger, "Food"), budget, 1));

        // Assert
        (await Mediator.Send(new GetBudgetQuery(budget))).Funds.Select(x => x.Name).ShouldBe(["Rent", "Food", "Old"]);
    }

    [Fact]
    public async Task MoveFund_WhenTargetHasAnArchivedFundWithTheSameName_ShouldMoveIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent");
        var target = await CreateBudgetAsync(ledger.Id, "Travel", "Food");
        await ArchiveAsync(target, "Food");

        // Act
        await Mediator.Send(new MoveFundCommand(FundId(ledger, "Food"), target, 0));

        // Assert
        (await Mediator.Send(new GetBudgetQuery(target))).Funds.Count(x => x.Name == "Food").ShouldBe(2);
    }

    [Fact]
    public async Task MoveFund_WhenTargetIsInAnotherLedger_ShouldThrowValidationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent");
        var other = await SeedLedgerAsync("Travel");

        // Act & Assert
        await Should.ThrowAsync<ValidationException>(() => Mediator.Send(new MoveFundCommand(FundId(ledger, "Food"), other.Budgets.Single().Id, 0)));
    }

    [Fact]
    public async Task MoveFund_WhenTargetHasAnActiveFundWithTheSameName_ShouldThrowValidationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent");
        var target = await CreateBudgetAsync(ledger.Id, "Food");

        // Act & Assert
        await Should.ThrowAsync<ValidationException>(() => Mediator.Send(new MoveFundCommand(FundId(ledger, "Food"), target, 0)));
    }

    [Fact]
    public async Task MoveFund_WhenItIsTheLastFundOfItsBudget_ShouldThrowValidationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        var target = await CreateBudgetAsync(ledger.Id, "Travel");

        // Act & Assert
        await Should.ThrowAsync<ValidationException>(() => Mediator.Send(new MoveFundCommand(FundId(ledger, "Food"), target, 0)));
    }

    [Fact]
    public async Task MoveFund_WhenTargetBudgetBelongsToAnotherUser_ShouldThrowAuthorizationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent");

        await MockAuthenticatedUserAsync();
        var other = await SeedLedgerAsync("Travel");

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() => Mediator.Send(new MoveFundCommand(other.Budgets.Single().Funds.Single().Id, ledger.Budgets.Single().Id, 0)));
    }

    private Task<Guid> CreateBudgetAsync(Guid ledgerId, params string[] fundNames)
        => Mediator.Send(new CreateBudgetCommand(ledgerId, $"Budget {Guid.NewGuid()}", [.. fundNames.Select(x => new CreateFundDTO(x))]));

    private async Task ArchiveAsync(Guid budgetId, string fundName)
    {
        var budget = await Mediator.Send(new GetBudgetQuery(budgetId));
        await Mediator.Send(new UpdateBudgetCommand(
            budgetId, budget.Name, [.. budget.Funds.Select(x => new UpdateFundDTO(x.Id, x.Name, x.Name == fundName))]));
    }
}
