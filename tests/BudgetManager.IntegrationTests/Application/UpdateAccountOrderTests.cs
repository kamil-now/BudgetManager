using BudgetManager.Application.Commands;
using BudgetManager.Application.Queries;
using BudgetManager.Application.Validators;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class UpdateAccountOrderTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    [Fact]
    public async Task UpdateAccountOrder_WhenValid_ShouldListAccountsInTheGivenOrder()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();
        var cash = ledger.Accounts.Single().Id;
        var bank = await Mediator.Send(new CreateAccountCommand(ledger.Id, new(0, "EUR"), "Bank"));
        var savings = await Mediator.Send(new CreateAccountCommand(ledger.Id, new(0, "EUR"), "Savings"));

        // Act
        await Mediator.Send(new UpdateAccountOrderCommand(ledger.Id, [bank, cash, savings]));

        // Assert
        (await Mediator.Send(new GetLedgerQuery(ledger.Id))).Accounts.Select(x => x.Name).ShouldBe(["Bank", "Cash", "Savings"]);
    }

    [Fact]
    public async Task UpdateAccountOrder_WhenLedgerHasArchivedAccounts_ShouldKeepThemAfterTheActiveAccounts()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();
        var cash = ledger.Accounts.Single().Id;
        var bank = await Mediator.Send(new CreateAccountCommand(ledger.Id, new(0, "EUR"), "Bank"));
        var savings = await Mediator.Send(new CreateAccountCommand(ledger.Id, new(0, "EUR"), "Savings"));
        await Mediator.Send(new UpdateAccountCommand(savings, "Savings", IsArchived: true));

        // Act
        await Mediator.Send(new UpdateAccountOrderCommand(ledger.Id, [cash, bank]));

        // Assert
        (await Mediator.Send(new GetLedgerQuery(ledger.Id))).Accounts.Select(x => x.Name).ShouldBe(["Cash", "Bank", "Savings"]);
    }

    [Fact]
    public async Task UpdateAccountOrder_WhenActiveAccountIsLeftOut_ShouldThrowValidationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();
        await Mediator.Send(new CreateAccountCommand(ledger.Id, new(0, "EUR"), "Bank"));

        // Act & Assert
        await Should.ThrowAsync<ValidationException>(() => Mediator.Send(new UpdateAccountOrderCommand(ledger.Id, [ledger.Accounts.Single().Id])));
    }

    [Fact]
    public async Task UpdateAccountOrder_WhenAccountIsListedTwice_ShouldThrowValidationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();
        var cash = ledger.Accounts.Single().Id;
        await Mediator.Send(new CreateAccountCommand(ledger.Id, new(0, "EUR"), "Bank"));

        // Act & Assert
        await Should.ThrowAsync<ValidationException>(() => Mediator.Send(new UpdateAccountOrderCommand(ledger.Id, [cash, cash])));
    }

    [Fact]
    public async Task UpdateAccountOrder_WhenArchivedAccountIsListed_ShouldThrowValidationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();
        var cash = ledger.Accounts.Single().Id;
        var bank = await Mediator.Send(new CreateAccountCommand(ledger.Id, new(0, "EUR"), "Bank"));
        await Mediator.Send(new UpdateAccountCommand(bank, "Bank", IsArchived: true));

        // Act & Assert
        await Should.ThrowAsync<ValidationException>(() => Mediator.Send(new UpdateAccountOrderCommand(ledger.Id, [cash, bank])));
    }

    [Fact]
    public async Task UpdateAccountOrder_WhenAccountBelongsToAnotherLedger_ShouldThrowValidationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();
        var otherLedger = await SeedLedgerAsync();

        // Act & Assert
        await Should.ThrowAsync<ValidationException>(() => Mediator.Send(new UpdateAccountOrderCommand(ledger.Id, [otherLedger.Accounts.Single().Id])));
    }

    [Fact]
    public async Task UpdateAccountOrder_WhenLedgerBelongsToAnotherUser_ShouldThrowAuthorizationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();

        await MockAuthenticatedUserAsync();

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() => Mediator.Send(new UpdateAccountOrderCommand(ledger.Id, [ledger.Accounts.Single().Id])));
    }
}
