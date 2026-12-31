using BudgetManager.Application.Commands;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class DeleteAccountTransactionTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    [Fact]
    public async Task DeleteAccountTransaction_WhenTransactionIsExpense_ShouldDeleteIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();
        var cash = budget.Accounts.Single().Id;
        var expense = await SeedExpenseAsync(cash, FundId(budget, "Food"), 40);

        // Act
        await Mediator.Send(new DeleteAccountTransactionCommand(cash, expense));

        // Assert
        (await DbContext.AccountTransactions.AnyAsync(x => x.Id == expense)).ShouldBeFalse();
    }

    [Fact]
    public async Task DeleteAccountTransaction_WhenIncomeIsAllocated_ShouldDeleteItsAllocationStepsAndRows()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");
        var cash = budget.Accounts.Single().Id;
        var income = await SeedIncomeAsync(cash, amounts: [new(FundId(budget, "Food"), 40), new(FundId(budget, "Food"), 60)]);
        var allocation = (await FindAllocationOfIncomeAsync(income)).ShouldNotBeNull();

        // Act
        await Mediator.Send(new DeleteAccountTransactionCommand(cash, income));

        // Assert
        (await DbContext.Allocations.AnyAsync(x => x.Id == allocation.Id)).ShouldBeFalse();
        (await DbContext.AllocationSteps.AnyAsync(x => x.AllocationId == allocation.Id)).ShouldBeFalse();
        (await DbContext.FundTransactions.AnyAsync(x => x.AllocationId == allocation.Id)).ShouldBeFalse();
    }

    [Fact]
    public async Task DeleteAccountTransaction_WhenTransactionIsPartOfTransfer_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();
        var cash = budget.Accounts.Single().Id;
        var card = await SeedAccountAsync(budget.Id);
        var transferId = await Mediator.Send(new CreateAccountTransferCommand(cash, card, new(10, "EUR"), DateTimeOffset.UtcNow, "Move"));
        var transfer = await DbContext.AccountTransfers.AsNoTracking().SingleAsync(x => x.Id == transferId);

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(new DeleteAccountTransactionCommand(cash, transfer.ExpenseId)));
        ex.Message.ShouldBe("Transaction is part of a transfer and can only be deleted with the transfer.");
    }

    [Fact]
    public async Task DeleteAccountTransaction_WhenTransactionIsInitialBalance_ShouldDeleteIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();
        var cash = budget.Accounts.Single().Id;
        var initialBalance = await DbContext.AccountTransactions.AsNoTracking().SingleAsync(x => x.AccountId == cash);

        // Act
        await Mediator.Send(new DeleteAccountTransactionCommand(cash, initialBalance.Id));

        // Assert
        (await DbContext.AccountTransactions.AnyAsync(x => x.Id == initialBalance.Id)).ShouldBeFalse();
    }

    [Fact]
    public async Task DeleteAccountTransaction_WhenAccountIsArchived_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();
        var cash = budget.Accounts.Single().Id;
        var expense = await SeedExpenseAsync(cash, FundId(budget, "Food"), 40);
        await Mediator.Send(new UpdateAccountCommand(cash, "Archived", IsArchived: true));

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(new DeleteAccountTransactionCommand(cash, expense)));
        ex.Message.ShouldBe("This operation is not allowed on an archived account.");
    }

    [Fact]
    public async Task DeleteAccountTransaction_WhenTransactionIsInitialBalance_And_AccountIsArchived_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();
        var cash = budget.Accounts.Single().Id;
        var initialBalance = await DbContext.AccountTransactions.AsNoTracking().SingleAsync(x => x.AccountId == cash);
        await Mediator.Send(new UpdateAccountCommand(cash, "Archived", IsArchived: true));

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(new DeleteAccountTransactionCommand(cash, initialBalance.Id)));
        ex.Message.ShouldBe("This operation is not allowed on an archived account.");
    }

    [Fact]
    public async Task DeleteAccountTransaction_WhenFundIsArchived_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");
        var cash = budget.Accounts.Single().Id;
        var expense = await SeedExpenseAsync(cash, FundId(budget, "Food"), 40);
        await ArchiveFundAsync(budget, "Food");

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(new DeleteAccountTransactionCommand(cash, expense)));
        ex.Message.ShouldBe("This operation is not allowed on an archived fund.");
    }

    [Fact]
    public async Task DeleteAccountTransaction_WhenAllocatedFundIsArchived_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");
        var cash = budget.Accounts.Single().Id;
        var income = await SeedIncomeAsync(cash, amounts: [new(FundId(budget, "Food"), 100)]);
        await ArchiveFundAsync(budget, "Food");

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(new DeleteAccountTransactionCommand(cash, income)));
        ex.Message.ShouldBe("This operation is not allowed on an archived fund.");
    }

    [Fact]
    public async Task DeleteAccountTransaction_WhenTransactionBelongsToAnotherUser_ShouldThrowAuthorizationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();
        var cash = budget.Accounts.Single().Id;
        var expense = await SeedExpenseAsync(cash, FundId(budget, "Food"), 40);

        await MockAuthenticatedUserAsync();

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() => Mediator.Send(new DeleteAccountTransactionCommand(cash, expense)));
    }

    [Fact]
    public async Task DeleteAccountTransaction_WhenTransactionIsBookedByAPosition_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (budget, positionId) = await SeedBudgetWithPositionAsync();
        var cash = budget.Accounts.Single().Id;
        await ClosePositionAsync(positionId, 130);
        var bookedId = (await GetPositionAsync(positionId)).ResultId!.Value;

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() =>
            Mediator.Send(new DeleteAccountTransactionCommand(cash, bookedId)));
        ex.Message.ShouldBe("Transaction is the result of a closed investment and can only be changed through the investment.");
    }
}
