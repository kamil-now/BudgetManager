using BudgetManager.Application.Commands;
using BudgetManager.Application.Queries;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class UpdateAccountTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    [Fact]
    public async Task UpdateAccount_WhenValid_ShouldRenameIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();
        var accountId = ledger.Accounts.Single().Id;

        // Act
        await Mediator.Send(new UpdateAccountCommand(accountId, "Bank"));

        // Assert
        (await Mediator.Send(new GetAccountQuery(accountId))).Name.ShouldBe("Bank");
    }

    [Fact]
    public async Task UpdateAccount_WhenNameIsUnchanged_ShouldNotConflictWithItself()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();

        // Act & Assert
        await Should.NotThrowAsync(() => Mediator.Send(new UpdateAccountCommand(ledger.Accounts.Single().Id, "Cash")));
    }

    [Fact]
    public async Task UpdateAccount_WhenNameIsTakenByAnotherAccount_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();
        var otherId = await Mediator.Send(new CreateAccountCommand(ledger.Id, new(0, "EUR"), "Bank"));

        // Act & Assert
        await Should.ThrowAsync<DomainException>(() => Mediator.Send(new UpdateAccountCommand(otherId, "Cash")));
    }

    [Fact]
    public async Task UpdateAccount_WhenNameIsTakenInAnotherLedger_ShouldSucceed()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();
        var otherLedger = await SeedLedgerAsync();
        var otherId = await Mediator.Send(new CreateAccountCommand(otherLedger.Id, new(0, "EUR"), "Bank"));

        // Act & Assert
        await Should.NotThrowAsync(() => Mediator.Send(new UpdateAccountCommand(ledger.Accounts.Single().Id, "Bank")));
    }

    [Fact]
    public async Task UpdateAccount_WhenArchived_ShouldMarkItArchived()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();
        var accountId = ledger.Accounts.Single().Id;

        // Act
        await Mediator.Send(new UpdateAccountCommand(accountId, "Cash", IsArchived: true));

        // Assert
        (await Mediator.Send(new GetAccountQuery(accountId))).IsArchived.ShouldBeTrue();
    }

    [Fact]
    public async Task UpdateAccount_WhenArchived_ShouldListItLast()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();
        await Mediator.Send(new CreateAccountCommand(ledger.Id, new(0, "EUR"), "Bank"));

        // Act
        await Mediator.Send(new UpdateAccountCommand(ledger.Accounts.Single().Id, "Cash", IsArchived: true));

        // Assert
        (await Mediator.Send(new GetLedgerQuery(ledger.Id))).Accounts.Select(x => x.Name).ShouldBe(["Bank", "Cash"]);
    }

    [Fact]
    public async Task UpdateAccount_WhenArchivedAccountIsRestored_ShouldListItFirst()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();
        var archivedId = ledger.Accounts.Single().Id;
        await Mediator.Send(new UpdateAccountCommand(archivedId, "Cash", IsArchived: true));
        await Mediator.Send(new CreateAccountCommand(ledger.Id, new(0, "EUR"), "Bank"));

        // Act
        await Mediator.Send(new UpdateAccountCommand(archivedId, "Cash"));

        // Assert
        (await Mediator.Send(new GetLedgerQuery(ledger.Id))).Accounts.Select(x => x.Name).ShouldBe(["Cash", "Bank"]);
    }

    [Fact]
    public async Task UpdateAccount_WhenNameIsTakenByAnArchivedAccount_ShouldSucceed()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();
        await Mediator.Send(new UpdateAccountCommand(ledger.Accounts.Single().Id, "Cash", IsArchived: true));
        var otherId = await Mediator.Send(new CreateAccountCommand(ledger.Id, new(0, "EUR"), "Bank"));

        // Act & Assert
        await Should.NotThrowAsync(() => Mediator.Send(new UpdateAccountCommand(otherId, "Cash")));
    }

    [Fact]
    public async Task UpdateAccount_WhenArchivedAccountIsRestored_And_NameIsTaken_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();
        var archivedId = ledger.Accounts.Single().Id;
        await Mediator.Send(new UpdateAccountCommand(archivedId, "Cash", IsArchived: true));
        await Mediator.Send(new CreateAccountCommand(ledger.Id, new(0, "EUR"), "Cash"));

        // Act & Assert
        await Should.ThrowAsync<DomainException>(() => Mediator.Send(new UpdateAccountCommand(archivedId, "Cash")));
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public async Task UpdateAccount_WhenNameIsEmpty_ShouldThrowValidationException(string? name)
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();

        // Act & Assert
        await Should.ThrowAsync<ValidationException>(() => Mediator.Send(new UpdateAccountCommand(ledger.Accounts.Single().Id, name!)));
    }

    [Fact]
    public async Task UpdateAccount_WhenAccountBelongsToAnotherUser_ShouldThrowAuthorizationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();

        await MockAuthenticatedUserAsync();

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() => Mediator.Send(new UpdateAccountCommand(ledger.Accounts.Single().Id, "Bank")));
    }
}
