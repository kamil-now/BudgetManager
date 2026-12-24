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
        var ledger = await SeedLedgerAsync();
        var accountId = ledger.Accounts.Single().Id;

        // Act
        await Mediator.Send(new UpdateInitialBalanceCommand(accountId, new(amount, "USD"), "Opening"));

        // Assert
        var initialBalance = await DbContext.AccountTransactions.AsNoTracking().SingleAsync(x => x.AccountId == accountId);
        initialBalance.ShouldSatisfyAllConditions(
            x => x.Value.ShouldBe(new Money(amount, "USD")),
            x => x.Title.ShouldBe("Opening"));
    }

    [Fact]
    public async Task UpdateInitialBalance_WhenItWasDeleted_ShouldThrowNotFoundException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();
        var accountId = ledger.Accounts.Single().Id;
        var initialBalance = await DbContext.AccountTransactions.AsNoTracking().SingleAsync(x => x.AccountId == accountId);
        await Mediator.Send(new DeleteAccountTransactionCommand(accountId, initialBalance.Id));

        // Act & Assert
        await Should.ThrowAsync<NotFoundException>(() =>
            Mediator.Send(new UpdateInitialBalanceCommand(accountId, new(70, "EUR"), "Opening")));
    }

    [Fact]
    public async Task UpdateInitialBalance_WhenAccountIsArchived_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();
        var accountId = ledger.Accounts.Single().Id;
        await Mediator.Send(new UpdateAccountCommand(accountId, "Archived", IsArchived: true));

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() =>
            Mediator.Send(new UpdateInitialBalanceCommand(accountId, new(70, "EUR"), "Opening")));
        ex.Message.ShouldBe("This operation is not allowed on an archived account.");
    }

    [Fact]
    public async Task UpdateInitialBalance_WhenAccountBelongsToAnotherUser_ShouldThrowAuthorizationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var otherUsersLedger = await SeedLedgerAsync();
        await MockAuthenticatedUserAsync();

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() =>
            Mediator.Send(new UpdateInitialBalanceCommand(otherUsersLedger.Accounts.Single().Id, new(70, "EUR"), "Opening")));
    }
}
