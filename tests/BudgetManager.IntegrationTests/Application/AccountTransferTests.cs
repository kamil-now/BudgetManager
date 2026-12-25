using BudgetManager.Application.Commands;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class AccountTransferTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private static readonly DateTimeOffset Date = new(2026, 5, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task CreateAccountTransfer_WhenCalled_ShouldCreateOppositeTransactions()
    {
        // Arrange
        var (source, target) = await SeedAccountsAsync();

        // Act
        var id = await Mediator.Send(new CreateAccountTransferCommand(source, target, new(100, "PLN"), Date, "title"));

        // Assert
        var transfer = await GetTransferAsync(id);
        transfer.ShouldSatisfyAllConditions(
            x => x.Expense.AccountId.ShouldBe(source),
            x => x.Expense.Value.ShouldBe(new Money(-100, "PLN")),
            x => x.Expense.Title.ShouldBeNull(),
            x => x.Income.AccountId.ShouldBe(target),
            x => x.Income.Value.ShouldBe(new Money(100, "PLN")),
            x => x.Income.Title.ShouldBe("title"));
    }

    [Fact]
    public async Task CreateAccountTransfer_WhenValueIsNegative_ShouldThrowDomainException()
    {
        // Arrange
        var (source, target) = await SeedAccountsAsync();

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() =>
            Mediator.Send(new CreateAccountTransferCommand(source, target, new(-100, "PLN"), Date, null)));
        ex.Message.ShouldBe("Transfer value must be positive.");
    }

    [Fact]
    public async Task CreateAccountTransfer_WhenTargetAccountIsArchived_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();
        var target = await SeedAccountAsync(ledger.Id, isArchived: true);

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() =>
            Mediator.Send(new CreateAccountTransferCommand(ledger.Accounts.Single().Id, target, new(100, "PLN"), Date, null)));
        ex.Message.ShouldBe("This operation is not allowed on an archived account.");
    }

    [Fact]
    public async Task CreateAccountTransfer_WhenSourceAccountIsArchived_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();
        var source = await SeedAccountAsync(ledger.Id, isArchived: true);

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() =>
            Mediator.Send(new CreateAccountTransferCommand(source, ledger.Accounts.Single().Id, new(100, "PLN"), Date, null)));
        ex.Message.ShouldBe("This operation is not allowed on an archived account.");
    }

    [Fact]
    public async Task CreateAccountTransfer_WhenTargetIsInAnotherLedger_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var sourceLedger = await SeedLedgerAsync();
        var targetLedger = await SeedLedgerAsync();

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() =>
            Mediator.Send(new CreateAccountTransferCommand(sourceLedger.Accounts.Single().Id, targetLedger.Accounts.Single().Id, new(100, "PLN"), Date, null)));
        ex.Message.ShouldBe("Transfer target account must belong to the same ledger as the source account.");
    }

    [Fact]
    public async Task CreateCurrencyExchange_WhenTargetAccountIsOmitted_ShouldExchangeWithinTheAccount()
    {
        // Arrange
        var (account, _) = await SeedAccountsAsync();

        // Act
        var id = await Mediator.Send(new CreateCurrencyExchangeCommand(account, null, new(90, "EUR"), new(100, "USD"), Date, null));

        // Assert
        var transfer = await GetTransferAsync(id);
        transfer.ShouldSatisfyAllConditions(
            x => x.Expense.AccountId.ShouldBe(account),
            x => x.Expense.Value.ShouldBe(new Money(-100, "USD")),
            x => x.Income.AccountId.ShouldBe(account),
            x => x.Income.Value.ShouldBe(new Money(90, "EUR")));
    }

    [Fact]
    public async Task CreateCurrencyExchange_WhenSellIsNegative_ShouldThrowDomainException()
    {
        // Arrange
        var (account, _) = await SeedAccountsAsync();

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() =>
            Mediator.Send(new CreateCurrencyExchangeCommand(account, null, new(90, "EUR"), new(-100, "USD"), Date, null)));
        ex.Message.ShouldBe("Exchange sell and buy values must be positive.");
    }

    [Fact]
    public async Task CreateCurrencyExchange_WhenAccountIsArchived_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();
        var account = await SeedAccountAsync(ledger.Id, isArchived: true);

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() =>
            Mediator.Send(new CreateCurrencyExchangeCommand(account, null, new(90, "EUR"), new(100, "USD"), Date, null)));
        ex.Message.ShouldBe("This operation is not allowed on an archived account.");
    }

    [Fact]
    public async Task UpdateAccountTransfer_WhenCalled_ShouldUpdateBothTransactions()
    {
        // Arrange
        var (source, target) = await SeedAccountsAsync();
        var id = await Mediator.Send(new CreateAccountTransferCommand(source, target, new(100, "PLN"), Date, null));
        var newDate = Date.AddDays(-1);

        // Act
        await Mediator.Send(new UpdateAccountTransferCommand(id, target, source, new(40, "PLN"), newDate, "updated"));

        // Assert
        var transfer = await GetTransferAsync(id);
        transfer.ShouldSatisfyAllConditions(
            x => x.Expense.AccountId.ShouldBe(target),
            x => x.Expense.Value.ShouldBe(new Money(-40, "PLN")),
            x => x.Expense.Date.ShouldBe(newDate),
            x => x.Expense.Title.ShouldBeNull(),
            x => x.Income.AccountId.ShouldBe(source),
            x => x.Income.Value.ShouldBe(new Money(40, "PLN")),
            x => x.Income.Date.ShouldBe(newDate),
            x => x.Income.Title.ShouldBe("updated"));
    }

    [Fact]
    public async Task UpdateAccountTransfer_WhenTransferBelongsToAnotherUser_ShouldThrowAuthorizationException()
    {
        // Arrange
        var (otherSource, otherTarget) = await SeedAccountsAsync();
        var id = await Mediator.Send(new CreateAccountTransferCommand(otherSource, otherTarget, new(100, "PLN"), Date, null));

        var (source, target) = await SeedAccountsAsync();

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() =>
            Mediator.Send(new UpdateAccountTransferCommand(id, source, target, new(40, "PLN"), Date, null)));
    }

    [Fact]
    public async Task UpdateAccountTransfer_WhenTargetAccountWasArchived_And_OnlyTitleChanges_ShouldThrowDomainException()
    {
        // Arrange
        var (source, target) = await SeedAccountsAsync();
        var id = await Mediator.Send(new CreateAccountTransferCommand(source, target, new(100, "PLN"), Date, null));
        await Mediator.Send(new UpdateAccountCommand(target, "Archived", IsArchived: true));

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() =>
            Mediator.Send(new UpdateAccountTransferCommand(id, source, target, new(100, "PLN"), Date, "renamed")));
        ex.Message.ShouldBe("This operation is not allowed on an archived account.");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task UpdateAccountTransfer_WhenArchivedAccountIsReplaced_ShouldThrowDomainException(bool sourceIsArchived)
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();
        var source = ledger.Accounts.Single().Id;
        var target = await SeedAccountAsync(ledger.Id);
        var replacement = await SeedAccountAsync(ledger.Id);
        var id = await Mediator.Send(new CreateAccountTransferCommand(source, target, new(100, "PLN"), Date, null));
        await Mediator.Send(new UpdateAccountCommand(sourceIsArchived ? source : target, "Archived", IsArchived: true));
        var command = sourceIsArchived
            ? new UpdateAccountTransferCommand(id, replacement, target, new(100, "PLN"), Date, null)
            : new UpdateAccountTransferCommand(id, source, replacement, new(100, "PLN"), Date, null);

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(command));
        ex.Message.ShouldBe("This operation is not allowed on an archived account.");
    }

    [Fact]
    public async Task UpdateCurrencyExchange_WhenCalled_ShouldUpdateBothTransactions()
    {
        // Arrange
        var (account, _) = await SeedAccountsAsync();
        var id = await Mediator.Send(new CreateCurrencyExchangeCommand(account, null, new(90, "EUR"), new(100, "USD"), Date, null));

        // Act
        await Mediator.Send(new UpdateCurrencyExchangeCommand(id, account, null, new(45, "EUR"), new(50, "USD"), Date, null));

        // Assert
        var transfer = await GetTransferAsync(id);
        transfer.ShouldSatisfyAllConditions(
            x => x.Expense.Value.ShouldBe(new Money(-50, "USD")),
            x => x.Income.Value.ShouldBe(new Money(45, "EUR")));
    }

    [Fact]
    public async Task UpdateCurrencyExchange_WhenArchivedAccountIsReplaced_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();
        var source = ledger.Accounts.Single().Id;
        var target = await SeedAccountAsync(ledger.Id);
        var replacement = await SeedAccountAsync(ledger.Id);
        var id = await Mediator.Send(new CreateCurrencyExchangeCommand(source, target, new(90, "EUR"), new(100, "USD"), Date, null));
        await Mediator.Send(new UpdateAccountCommand(target, "Archived", IsArchived: true));

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() =>
            Mediator.Send(new UpdateCurrencyExchangeCommand(id, source, replacement, new(90, "EUR"), new(100, "USD"), Date, null)));
        ex.Message.ShouldBe("This operation is not allowed on an archived account.");
    }

    [Fact]
    public async Task UpdateCurrencyExchange_WhenTargetIsInAnotherLedger_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();
        var otherLedger = await SeedLedgerAsync();
        var account = ledger.Accounts.Single().Id;
        var id = await Mediator.Send(new CreateCurrencyExchangeCommand(account, null, new(90, "EUR"), new(100, "USD"), Date, null));

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() =>
            Mediator.Send(new UpdateCurrencyExchangeCommand(id, account, otherLedger.Accounts.Single().Id, new(90, "EUR"), new(100, "USD"), Date, null)));
        ex.Message.ShouldBe("Transfer target account must belong to the same ledger as the source account.");
    }

    [Fact]
    public async Task UpdateAccountTransfer_WhenBothAccountsAreInAnotherLedger_ShouldThrowDomainException_And_KeepTheTransfer()
    {
        // Arrange
        var (source, target) = await SeedAccountsAsync();
        var otherLedger = await SeedLedgerAsync();
        var otherTarget = await SeedAccountAsync(otherLedger.Id);
        var id = await Mediator.Send(new CreateAccountTransferCommand(source, target, new(100, "PLN"), Date, null));

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() =>
            Mediator.Send(new UpdateAccountTransferCommand(id, otherLedger.Accounts.Single().Id, otherTarget, new(40, "PLN"), Date, null)));
        ex.Message.ShouldBe("Transfer accounts must belong to the same ledger as the current accounts.");
        var transfer = await GetTransferAsync(id);
        transfer.ShouldSatisfyAllConditions(
            x => x.Expense.AccountId.ShouldBe(source),
            x => x.Expense.Value.ShouldBe(new Money(-100, "PLN")),
            x => x.Income.AccountId.ShouldBe(target),
            x => x.Income.Value.ShouldBe(new Money(100, "PLN")));
    }

    private async Task<(Guid Source, Guid Target)> SeedAccountsAsync()
    {
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();
        return (ledger.Accounts.Single().Id, await SeedAccountAsync(ledger.Id));
    }

    private Task<AccountTransfer> GetTransferAsync(Guid id)
        => DbContext.AccountTransfers.AsNoTracking().Include(x => x.Expense).Include(x => x.Income).SingleAsync(x => x.Id == id);
}
