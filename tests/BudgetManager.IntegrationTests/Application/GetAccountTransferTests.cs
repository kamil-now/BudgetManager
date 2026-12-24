using BudgetManager.Application.Commands;
using BudgetManager.Application.Queries;
using BudgetManager.Application.Validators;
using BudgetManager.Domain.Models;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class GetAccountTransferTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private static readonly DateTimeOffset Date = new(2026, 5, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task GetAccountTransfer_WhenTransfer_ShouldReturnTargetAndNoReceived()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();
        var source = ledger.Accounts.Single().Id;
        var target = await SeedAccountAsync(ledger.Id);
        var transferId = await Mediator.Send(new CreateAccountTransferCommand(source, target, new(100, "PLN"), Date, "Move"));

        // Act
        var result = await Mediator.Send(new GetAccountTransferQuery(source, transferId));

        // Assert
        result.ShouldSatisfyAllConditions(
            x => x.Id.ShouldBe(transferId),
            x => x.AccountId.ShouldBe(source),
            x => x.TargetAccountId.ShouldBe(target),
            x => x.Value.ShouldBe(new Money(100, "PLN")),
            x => x.Received.ShouldBeNull(),
            x => x.Date.ShouldBe(Date),
            x => x.Title.ShouldBe("Move"));
    }

    [Fact]
    public async Task GetAccountTransfer_WhenQueriedThroughTargetAccount_ShouldStillStartFromTheSource()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();
        var source = ledger.Accounts.Single().Id;
        var target = await SeedAccountAsync(ledger.Id);
        var transferId = await Mediator.Send(new CreateAccountTransferCommand(source, target, new(100, "PLN"), Date, "Move"));

        // Act
        var result = await Mediator.Send(new GetAccountTransferQuery(target, transferId));

        // Assert
        result.ShouldSatisfyAllConditions(
            x => x.AccountId.ShouldBe(source),
            x => x.TargetAccountId.ShouldBe(target));
    }

    [Fact]
    public async Task GetAccountTransfer_WhenCurrencyExchange_ShouldReturnSoldAndReceived()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();
        var accountId = ledger.Accounts.Single().Id;
        var exchangeId = await Mediator.Send(new CreateCurrencyExchangeCommand(accountId, null, Buy: new(90, "EUR"), Sell: new(100, "USD"), Date, null));

        // Act
        var result = await Mediator.Send(new GetAccountTransferQuery(accountId, exchangeId));

        // Assert
        result.ShouldSatisfyAllConditions(
            x => x.Value.ShouldBe(new Money(100, "USD")),
            x => x.Received.ShouldBe(new Money(90, "EUR")));
    }

    [Fact]
    public async Task GetAccountTransfer_WhenTransferBelongsToAnotherUser_ShouldThrowAuthorizationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var otherUsersLedger = await SeedLedgerAsync();
        var target = await SeedAccountAsync(otherUsersLedger.Id);
        var transferId = await Mediator.Send(
            new CreateAccountTransferCommand(otherUsersLedger.Accounts.Single().Id, target, new(100, "PLN"), Date, null));

        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() =>
            Mediator.Send(new GetAccountTransferQuery(ledger.Accounts.Single().Id, transferId)));
    }
}
