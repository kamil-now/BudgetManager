using BudgetManager.Application.Commands;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class DeleteAccountTransferTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    [Fact]
    public async Task DeleteAccountTransfer_WhenTransferExists_ShouldDeleteItWithBothTransactions()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();
        var cash = budget.Accounts.Single().Id;
        var card = await SeedAccountAsync(budget.Id);
        var transferId = await Mediator.Send(new CreateAccountTransferCommand(cash, card, new(10, "EUR"), DateTimeOffset.UtcNow, "Move"));
        var transfer = await DbContext.AccountTransfers.AsNoTracking().SingleAsync(x => x.Id == transferId);
        Guid[] legs = [transfer.ExpenseId, transfer.IncomeId];

        // Act
        await Mediator.Send(new DeleteAccountTransferCommand(cash, transferId));

        // Assert
        (await DbContext.AccountTransfers.AnyAsync(x => x.Id == transferId)).ShouldBeFalse();
        (await DbContext.AccountTransactions.AnyAsync(x => legs.Contains(x.Id))).ShouldBeFalse();
    }

    [Fact]
    public async Task DeleteAccountTransfer_WhenTransferIsCurrencyExchange_ShouldDeleteItWithBothTransactions()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();
        var cash = budget.Accounts.Single().Id;
        var exchangeId = await Mediator.Send(new CreateCurrencyExchangeCommand(cash, null, new(110, "USD"), new(100, "EUR"), DateTimeOffset.UtcNow, "Exchange"));
        var exchange = await DbContext.AccountTransfers.AsNoTracking().SingleAsync(x => x.Id == exchangeId);
        Guid[] legs = [exchange.ExpenseId, exchange.IncomeId];

        // Act
        await Mediator.Send(new DeleteAccountTransferCommand(cash, exchangeId));

        // Assert
        (await DbContext.AccountTransfers.AnyAsync(x => x.Id == exchangeId)).ShouldBeFalse();
        (await DbContext.AccountTransactions.AnyAsync(x => legs.Contains(x.Id))).ShouldBeFalse();
    }

    [Fact]
    public async Task DeleteAccountTransfer_WhenAccountIsTheTarget_ShouldDeleteIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();
        var cash = budget.Accounts.Single().Id;
        var card = await SeedAccountAsync(budget.Id);
        var transferId = await Mediator.Send(new CreateAccountTransferCommand(cash, card, new(10, "EUR"), DateTimeOffset.UtcNow, "Move"));

        // Act
        await Mediator.Send(new DeleteAccountTransferCommand(card, transferId));

        // Assert
        (await DbContext.AccountTransfers.AnyAsync(x => x.Id == transferId)).ShouldBeFalse();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DeleteAccountTransfer_WhenAccountIsArchived_ShouldThrowDomainException(bool sourceIsArchived)
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();
        var cash = budget.Accounts.Single().Id;
        var card = await SeedAccountAsync(budget.Id);
        var transferId = await Mediator.Send(new CreateAccountTransferCommand(cash, card, new(10, "EUR"), DateTimeOffset.UtcNow, "Move"));
        await Mediator.Send(new UpdateAccountCommand(sourceIsArchived ? cash : card, "Archived", IsArchived: true));

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(new DeleteAccountTransferCommand(card, transferId)));
        ex.Message.ShouldBe("This operation is not allowed on an archived account.");
    }

    [Fact]
    public async Task DeleteAccountTransfer_WhenAccountOfCurrencyExchangeIsArchived_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();
        var cash = budget.Accounts.Single().Id;
        var exchangeId = await Mediator.Send(new CreateCurrencyExchangeCommand(cash, null, new(110, "USD"), new(100, "EUR"), DateTimeOffset.UtcNow, "Exchange"));
        await Mediator.Send(new UpdateAccountCommand(cash, "Archived", IsArchived: true));

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(new DeleteAccountTransferCommand(cash, exchangeId)));
        ex.Message.ShouldBe("This operation is not allowed on an archived account.");
    }

    [Fact]
    public async Task DeleteAccountTransfer_WhenTransferBelongsToAnotherUser_ShouldThrowAuthorizationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();
        var cash = budget.Accounts.Single().Id;
        var card = await SeedAccountAsync(budget.Id);
        var transferId = await Mediator.Send(new CreateAccountTransferCommand(cash, card, new(10, "EUR"), DateTimeOffset.UtcNow, "Move"));

        await MockAuthenticatedUserAsync();

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() => Mediator.Send(new DeleteAccountTransferCommand(cash, transferId)));
    }
}
