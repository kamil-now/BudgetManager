using BudgetManager.Application.Commands;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class UpdateExpenseTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private static readonly DateTimeOffset Date = new(2026, 3, 15, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task UpdateExpense_WhenCalled_ShouldReplaceItsValues()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent");
        var otherAccountId = await SeedAccountAsync(ledger.Id);
        var rent = FundId(ledger, "Rent");
        var id = await SeedExpenseAsync(ledger.Accounts.Single().Id, FundId(ledger, "Food"), 40);

        // Act
        await Mediator.Send(new UpdateExpenseCommand(id, otherAccountId, rent, new(-55, "USD"), Date, "Updated Title"));

        // Assert
        var expense = await GetTransactionAsync(id);
        expense.ShouldSatisfyAllConditions(
            x => x.AccountId.ShouldBe(otherAccountId),
            x => x.FundId.ShouldBe(rent),
            x => x.Value.ShouldBe(new Money(-55, "USD")),
            x => x.Date.ShouldBe(Date),
            x => x.Title.ShouldBe("Updated Title"));
    }

    [Fact]
    public async Task UpdateExpense_WhenFundChanges_ShouldMoveThePaymentToTheNewFund()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent");
        var accountId = ledger.Accounts.Single().Id;
        var food = FundId(ledger, "Food");
        var rent = FundId(ledger, "Rent");
        var id = await SeedExpenseAsync(accountId, food, 40);

        // Act
        await Mediator.Send(new UpdateExpenseCommand(id, accountId, rent, new(-40, "EUR"), Date, "Groceries"));

        // Assert
        (await FundBalanceAsync(ledger.Id, food)).ShouldBe(0);
        (await FundBalanceAsync(ledger.Id, rent)).ShouldBe(-40);
    }

    [Fact]
    public async Task UpdateExpense_WhenAccountBelongsToAnotherLedger_ShouldThrowDomainExceptionAndKeepIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        var otherLedger = await SeedLedgerAsync();
        var accountId = ledger.Accounts.Single().Id;
        var food = FundId(ledger, "Food");
        var id = await SeedExpenseAsync(accountId, food, 40);
        var command = new UpdateExpenseCommand(id, otherLedger.Accounts.Single().Id, food, new(-40, "EUR"), Date, "Groceries");

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(command));
        ex.Message.ShouldBe("Transaction target account must belong to the same ledger as the current account.");
        (await GetTransactionAsync(id)).AccountId.ShouldBe(accountId);
    }

    [Fact]
    public async Task UpdateExpense_WhenAccountBelongsToAnotherUser_ShouldThrowAuthorizationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var otherUsersLedger = await SeedLedgerAsync();

        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        var food = FundId(ledger, "Food");
        var id = await SeedExpenseAsync(ledger.Accounts.Single().Id, food, 40);
        var command = new UpdateExpenseCommand(id, otherUsersLedger.Accounts.Single().Id, food, new(-40, "EUR"), Date, "Groceries");

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() => Mediator.Send(command));
    }

    [Fact]
    public async Task UpdateExpense_WhenFundBelongsToAnotherLedger_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        var otherLedger = await SeedLedgerAsync("Rent");
        var accountId = ledger.Accounts.Single().Id;
        var id = await SeedExpenseAsync(accountId, FundId(ledger, "Food"), 40);
        var command = new UpdateExpenseCommand(id, accountId, FundId(otherLedger, "Rent"), new(-40, "EUR"), Date, "Groceries");

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(command));
        ex.Message.ShouldBe("Fund must belong to a budget in the account's ledger.");
    }

    [Fact]
    public async Task UpdateExpense_WhenValueIsPositive_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        var accountId = ledger.Accounts.Single().Id;
        var food = FundId(ledger, "Food");
        var id = await SeedExpenseAsync(accountId, food, 40);

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() =>
            Mediator.Send(new UpdateExpenseCommand(id, accountId, food, new(40, "EUR"), Date, "Groceries")));
        ex.Message.ShouldBe("Only an expense can be paid from a fund.");
    }

    [Fact]
    public async Task UpdateExpense_WhenTransactionIsAllocatedIncome_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        var accountId = ledger.Accounts.Single().Id;
        var food = FundId(ledger, "Food");
        var id = await SeedIncomeAsync(accountId, amounts: new FundAmount(food, 100));

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() =>
            Mediator.Send(new UpdateExpenseCommand(id, accountId, food, new(-100, "EUR"), Date, "Groceries")));
        ex.Message.ShouldBe("Transaction has fund allocations; send a new allocation.");
    }

    [Fact]
    public async Task UpdateExpense_WhenTransactionIsPartOfTransfer_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        var source = ledger.Accounts.Single().Id;
        var target = await SeedAccountAsync(ledger.Id);
        var transferId = await Mediator.Send(new CreateAccountTransferCommand(source, target, new(100, "EUR"), Date, null));
        var transfer = await DbContext.AccountTransfers.AsNoTracking().SingleAsync(x => x.Id == transferId);
        var command = new UpdateExpenseCommand(transfer.ExpenseId, source, FundId(ledger, "Food"), new(-500, "EUR"), Date, null);

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(command));
        ex.Message.ShouldBe("Transaction is part of a transfer and can only be changed through the transfer.");
    }

    [Fact]
    public async Task UpdateExpense_WhenTransactionIsInitialBalance_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        var accountId = ledger.Accounts.Single().Id;
        var initialBalance = await DbContext.AccountTransactions.AsNoTracking().SingleAsync(x => x.AccountId == accountId);
        var command = new UpdateExpenseCommand(initialBalance.Id, accountId, FundId(ledger, "Food"), new(-10, "EUR"), initialBalance.Date, "Initial balance");

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(command));
        ex.Message.ShouldBe("Initial balance cannot be changed as an income or an expense.");
    }

    [Fact]
    public async Task UpdateExpense_WhenArchivedAccountIsReplaced_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        var accountId = ledger.Accounts.Single().Id;
        var otherAccountId = await SeedAccountAsync(ledger.Id);
        var food = FundId(ledger, "Food");
        var id = await SeedExpenseAsync(accountId, food, 40);
        await Mediator.Send(new UpdateAccountCommand(accountId, "Archived", IsArchived: true));

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() =>
            Mediator.Send(new UpdateExpenseCommand(id, otherAccountId, food, new(-40, "EUR"), Date, "Groceries")));
        ex.Message.ShouldBe("This operation is not allowed on an archived account.");
    }

    [Fact]
    public async Task UpdateExpense_WhenArchivedFundIsReplaced_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent");
        var accountId = ledger.Accounts.Single().Id;
        var id = await SeedExpenseAsync(accountId, FundId(ledger, "Food"), 40);
        await ArchiveFundAsync(ledger, "Food");

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() =>
            Mediator.Send(new UpdateExpenseCommand(id, accountId, FundId(ledger, "Rent"), new(-40, "EUR"), Date, "Groceries")));
        ex.Message.ShouldBe("This operation is not allowed on an archived fund.");
    }

    [Fact]
    public async Task UpdateExpense_WhenNewFundIsArchived_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent");
        var accountId = ledger.Accounts.Single().Id;
        var id = await SeedExpenseAsync(accountId, FundId(ledger, "Food"), 40);
        await ArchiveFundAsync(ledger, "Rent");

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() =>
            Mediator.Send(new UpdateExpenseCommand(id, accountId, FundId(ledger, "Rent"), new(-40, "EUR"), Date, "Groceries")));
        ex.Message.ShouldBe("This operation is not allowed on an archived fund.");
    }

    private Task<AccountTransaction> GetTransactionAsync(Guid id)
        => DbContext.AccountTransactions.AsNoTracking().SingleAsync(x => x.Id == id);
}
