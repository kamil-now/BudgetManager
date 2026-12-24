using BudgetManager.Application.Commands;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class CreateExpenseTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private static readonly DateTimeOffset Date = new(2026, 5, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task CreateExpense_WhenCalled_ShouldCreateTransactionPaidFromTheFund()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        var accountId = ledger.Accounts.Single().Id;
        var food = FundId(ledger, "Food");

        // Act
        var id = await Mediator.Send(new CreateExpenseCommand(new(-40, "EUR"), accountId, food, Date, "Groceries"));

        // Assert
        var expense = await DbContext.AccountTransactions.AsNoTracking().SingleAsync(x => x.Id == id);
        expense.ShouldSatisfyAllConditions(
            x => x.AccountId.ShouldBe(accountId),
            x => x.FundId.ShouldBe(food),
            x => x.Value.ShouldBe(new Money(-40, "EUR")),
            x => x.Date.ShouldBe(Date),
            x => x.Title.ShouldBe("Groceries"),
            x => x.IsInitial.ShouldBeFalse());
    }

    [Fact]
    public async Task CreateExpense_WhenFundHasMoney_ShouldLowerFundAndLeaveUnallocatedUnchanged()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        var accountId = await SeedAccountAsync(ledger.Id, initialBalance: 50);
        var food = FundId(ledger, "Food");
        await SeedIncomeAsync(accountId, amounts: new FundAmount(food, 150));

        // Act
        await Mediator.Send(new CreateExpenseCommand(new(-40, "EUR"), accountId, food, Date, "Groceries"));

        // Assert
        (await FundBalanceAsync(ledger.Id, food)).ShouldBe(110);
        (await UnallocatedAsync(ledger.Id)).ShouldBe(50);
    }

    [Fact]
    public async Task CreateExpense_WhenFundIsOverspent_ShouldLetItGoNegative()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        var food = FundId(ledger, "Food");

        // Act
        await Mediator.Send(new CreateExpenseCommand(new(-40, "EUR"), ledger.Accounts.Single().Id, food, Date, "Groceries"));

        // Assert
        (await FundBalanceAsync(ledger.Id, food)).ShouldBe(-40);
    }

    [Fact]
    public async Task CreateExpense_WhenAccountIsArchived_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        var accountId = await SeedAccountAsync(ledger.Id, isArchived: true);
        var command = new CreateExpenseCommand(new(-10, "EUR"), accountId, FundId(ledger, "Food"), Date, "Shop");

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(command));
        ex.Message.ShouldBe("This operation is not allowed on an archived account.");
    }

    [Fact]
    public async Task CreateExpense_WhenFundIsArchived_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        await ArchiveFundAsync(ledger, "Food");
        var command = new CreateExpenseCommand(new(-10, "EUR"), ledger.Accounts.Single().Id, FundId(ledger, "Food"), Date, "Shop");

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(command));
        ex.Message.ShouldBe("This operation is not allowed on an archived fund.");
    }

    [Fact]
    public async Task CreateExpense_WhenValueIsPositive_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        var command = new CreateExpenseCommand(new(100, "EUR"), ledger.Accounts.Single().Id, FundId(ledger, "Food"), Date, "Salary");

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(command));
        ex.Message.ShouldBe("Only an expense can be paid from a fund.");
    }

    [Fact]
    public async Task CreateExpense_WhenValueIsNotValid_ShouldThrowValidationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        var command = new CreateExpenseCommand(new(-1.234m, "EUR"), ledger.Accounts.Single().Id, FundId(ledger, "Food"), Date, "Groceries");

        // Act & Assert
        await Should.ThrowAsync<ValidationException>(() => Mediator.Send(command));
    }

    [Fact]
    public async Task CreateExpense_WhenFundBelongsToAnotherLedger_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        var otherLedger = await SeedLedgerAsync("Rent");
        var command = new CreateExpenseCommand(new(-100, "EUR"), ledger.Accounts.Single().Id, FundId(otherLedger, "Rent"), Date, "Groceries");

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(command));
        ex.Message.ShouldBe("Fund must belong to a budget in the account's ledger.");
    }

    [Fact]
    public async Task CreateExpense_WhenFundBelongsToAnotherUser_ShouldThrowAuthorizationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var otherUsersLedger = await SeedLedgerAsync("Food");

        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();
        var command = new CreateExpenseCommand(new(-100, "EUR"), ledger.Accounts.Single().Id, FundId(otherUsersLedger, "Food"), Date, "Groceries");

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() => Mediator.Send(command));
    }
}
