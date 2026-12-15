using BudgetManager.Application.Commands;
using BudgetManager.Application.Models;
using BudgetManager.Application.Queries;
using BudgetManager.Application.Validators;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Enums;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class GetLedgerTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    [Fact]
    public async Task GetLedger_WhenLedgerBelongsToAnotherUser_ShouldThrowAuthorizationException()
    {
        // Arrange
        var ledgerId = await CreateLedgerOfAnotherUserAsync();

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() => Mediator.Send(new GetLedgerQuery(ledgerId)));
    }

    [Fact]
    public async Task GetLedger_WhenLedgerIsCreated_ShouldListAccountsAndFundsInTheOrderOfTheCommand()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledgerId = await Mediator.Send(new CreateLedgerCommand(
            $"Ledger {Guid.NewGuid()}",
            [new CreateBudgetDTO("Budget", [new CreateFundDTO("Rent"), new CreateFundDTO("Bills")])],
            [new CreateAccountDTO(new(0, "EUR"), "Savings"), new CreateAccountDTO(new(0, "EUR"), "Cash")]));

        // Act
        var result = await Mediator.Send(new GetLedgerQuery(ledgerId));

        // Assert
        result.Accounts.Select(x => x.Name).ShouldBe(["Savings", "Cash"]);
        result.Budgets.Single().Funds.Select(x => x.Name).ShouldBe(["Rent", "Bills"]);
    }

    [Fact]
    public async Task GetLedger_WhenLedgerIsCreated_ShouldListBudgetsInTheOrderOfTheCommand()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledgerId = await Mediator.Send(new CreateLedgerCommand(
            $"Ledger {Guid.NewGuid()}",
            [new CreateBudgetDTO("Home", [new CreateFundDTO("Rent")]), new CreateBudgetDTO("Daily", [new CreateFundDTO("Food")])],
            [new CreateAccountDTO(new(0, "EUR"), "Cash")]));

        // Act
        var result = await Mediator.Send(new GetLedgerQuery(ledgerId));

        // Assert
        result.Budgets.Select(x => x.Name).ShouldBe(["Home", "Daily"]);
    }

    [Fact]
    public async Task GetLedgerStatistics_WhenLedgerBelongsToAnotherUser_ShouldThrowAuthorizationException()
    {
        // Arrange
        var ledgerId = await CreateLedgerOfAnotherUserAsync();

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() => Mediator.Send(new GetLedgerStatisticsQuery(ledgerId, new())));
    }

    [Fact]
    public async Task GetLedger_WhenAccountAndFundAreArchived_ShouldReturnThemMarkedWithTheirBalances()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        var account = ledger.Accounts.Single();
        var budget = ledger.Budgets.Single();
        await Mediator.Send(new CreateAccountTransactionCommand(account.Id, new(40, "EUR"), DateTimeOffset.UtcNow, "Salary",
            new AllocationInput(Lines: [new(FundId(ledger, "Food"), 0, AllocationType.Remainder)])));
        await Mediator.Send(new CreateAccountTransactionCommand(account.Id, new(60, "EUR"), DateTimeOffset.UtcNow, "Bonus"));
        await Mediator.Send(new UpdateAccountCommand(account.Id, account.Name, IsArchived: true));
        await Mediator.Send(new UpdateBudgetCommand(budget.Id, budget.Name, [new UpdateFundDTO(FundId(ledger, "Food"), "Food", IsArchived: true)]));

        // Act
        var result = await Mediator.Send(new GetLedgerQuery(ledger.Id));

        // Assert
        result.Accounts.ShouldHaveSingleItem().ShouldSatisfyAllConditions(
            x => x.IsArchived.ShouldBeTrue(),
            x => x.Balance["EUR"].ShouldBe(100));
        result.Budgets.Single().Funds.ShouldHaveSingleItem().ShouldSatisfyAllConditions(
            x => x.IsArchived.ShouldBeTrue(),
            x => x.Balance["EUR"].ShouldBe(40));
    }

    [Fact]
    public async Task GetLedger_WhenLedgerBelongsToTheUser_ShouldReturnLedger()
    {
        // Arrange
        var userId = await MockAuthenticatedUserAsync();
        var ledger = await EntityStore.CreateAsync(new Ledger { OwnerId = userId, Name = "Own Ledger" });
        await EntityStore.SaveChangesAsync();

        // Act
        var result = await Mediator.Send(new GetLedgerQuery(ledger.Id));

        // Assert
        result.ShouldNotBeNull();
        result.Id.ShouldBe(ledger.Id);
    }

    private async Task<Guid> CreateLedgerOfAnotherUserAsync()
    {
        var otherUserId = await MockAuthenticatedUserAsync();
        var ledger = await EntityStore.CreateAsync(new Ledger { OwnerId = otherUserId, Name = "Other User Ledger" });
        await EntityStore.SaveChangesAsync();

        await MockAuthenticatedUserAsync();

        return ledger.Id;
    }
}
