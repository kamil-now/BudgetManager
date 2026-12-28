using BudgetManager.Application.Commands;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class UpdateInitialBalanceTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    [Theory]
    [InlineData(70)]
    [InlineData(-70)]
    public async Task UpdateInitialBalance_WhenCalled_ShouldReplaceItsValueAndTitle(decimal amount)
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();
        var accountId = budget.Accounts.Single().Id;
        var id = await InitialBalanceIdAsync(accountId);

        // Act
        await Mediator.Send(new UpdateInitialBalanceCommand(id, accountId, new(amount, "USD"), "Opening"));

        // Assert
        var initialBalance = await DbContext.AccountTransactions.AsNoTracking().SingleAsync(x => x.AccountId == accountId);
        initialBalance.ShouldSatisfyAllConditions(
            x => x.Value.ShouldBe(new Money(amount, "USD")),
            x => x.Title.ShouldBe("Opening"));
    }

    [Fact]
    public async Task UpdateInitialBalance_WhenItWasDeleted_ShouldThrowAuthorizationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();
        var accountId = budget.Accounts.Single().Id;
        var id = await InitialBalanceIdAsync(accountId);
        await Mediator.Send(new DeleteAccountTransactionCommand(accountId, id));

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() =>
            Mediator.Send(new UpdateInitialBalanceCommand(id, accountId, new(70, "EUR"), "Opening")));
    }

    [Fact]
    public async Task UpdateInitialBalance_WhenAccountIsArchived_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();
        var accountId = budget.Accounts.Single().Id;
        var id = await InitialBalanceIdAsync(accountId);
        await Mediator.Send(new UpdateAccountCommand(accountId, "Archived", IsArchived: true));

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() =>
            Mediator.Send(new UpdateInitialBalanceCommand(id, accountId, new(70, "EUR"), "Opening")));
        ex.Message.ShouldBe("This operation is not allowed on an archived account.");
    }

    [Fact]
    public async Task UpdateInitialBalance_WhenAccountBelongsToAnotherUser_ShouldThrowAuthorizationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var otherUsersBudget = await SeedBudgetAsync();
        var accountId = otherUsersBudget.Accounts.Single().Id;
        var id = await InitialBalanceIdAsync(accountId);
        await MockAuthenticatedUserAsync();

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() =>
            Mediator.Send(new UpdateInitialBalanceCommand(id, accountId, new(70, "EUR"), "Opening")));
    }

    [Fact]
    public async Task UpdateInitialBalance_WhenAccountHasAnotherInitialBalance_ShouldUpdateOnlyTheGivenOne()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();
        var accountId = budget.Accounts.Single().Id;
        var id = await SeedInitialBalanceAsync(accountId, new Money(50, "USD"));

        // Act
        await Mediator.Send(new UpdateInitialBalanceCommand(id, accountId, new(70, "USD"), "Opening"));

        // Assert
        var initialBalances = await DbContext.AccountTransactions.AsNoTracking().Where(x => x.AccountId == accountId).ToArrayAsync();
        initialBalances.Select(x => (x.Value, x.Title)).ShouldBe([(new Money(0, "EUR"), null), (new Money(70, "USD"), "Opening")], ignoreOrder: true);
    }

    [Fact]
    public async Task UpdateInitialBalance_WhenAnotherInitialBalanceHasTheCurrency_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();
        var accountId = budget.Accounts.Single().Id;
        var id = await InitialBalanceIdAsync(accountId);
        await SeedInitialBalanceAsync(accountId, new Money(50, "USD"));

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() =>
            Mediator.Send(new UpdateInitialBalanceCommand(id, accountId, new(70, "USD"), "Opening")));
        ex.Message.ShouldBe("Initial balance in USD already exists in the account.");
    }
}
