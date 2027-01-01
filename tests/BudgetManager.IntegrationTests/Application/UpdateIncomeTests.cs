using BudgetManager.Application.Commands;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Enums;
using BudgetManager.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class UpdateIncomeTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private static readonly DateTimeOffset Date = new(2026, 3, 15, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task UpdateIncome_WhenStepsAreGiven_ShouldReplaceTheAllocationWithItsStepsAndRows()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food", "Rent");
        var accountId = budget.Accounts.Single().Id;
        var food = FundId(budget, "Food");
        var rent = FundId(budget, "Rent");
        var id = await SeedIncomeAsync(accountId, amounts: new FundAmount(food, 100));

        // Act
        await Mediator.Send(new UpdateIncomeCommand(id, accountId, new(200, "USD"), Date, "Salary",
            [new(rent, 0, AllocationStepType.Fixed, 50), new(food, 1, AllocationStepType.Remainder)]));

        // Assert
        var allocation = await DbContext.Allocations
            .AsNoTracking()
            .Include(x => x.Steps.OrderBy(s => s.Sequence))
            .Include(x => x.Transactions)
            .SingleAsync(x => x.BudgetId == budget.Id);
        allocation.ShouldSatisfyAllConditions(
            x => x.IncomeId.ShouldBe(id),
            x => x.Currency.ShouldBe("USD"),
            x => x.Date.ShouldBe(Date),
            x => x.Steps.Select(s => (s.FundId, s.Type, s.Value)).ShouldBe([
                (rent, AllocationStepType.Fixed, 50m),
                (food, AllocationStepType.Remainder, null)]),
            x => x.Transactions.Select(t => (t.FundId, t.Amount)).ShouldBe([(rent, 50m), (food, 150m)], ignoreOrder: true));
    }

    [Fact]
    public async Task UpdateIncome_WhenStepsAreEmpty_ShouldRemoveTheAllocation()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");
        var accountId = budget.Accounts.Single().Id;
        var id = await SeedIncomeAsync(accountId, amounts: new FundAmount(FundId(budget, "Food"), 100));

        // Act
        await Mediator.Send(new UpdateIncomeCommand(id, accountId, new(100, "EUR"), Date, "Bonus", []));

        // Assert
        (await FindAllocationOfIncomeAsync(id)).ShouldBeNull();
    }

    [Fact]
    public async Task UpdateIncome_WhenStepsAreNotGiven_ShouldKeepTheAllocationAndSyncItsDate()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");
        var accountId = budget.Accounts.Single().Id;
        var id = await SeedIncomeAsync(accountId, amounts: new FundAmount(FundId(budget, "Food"), 100));

        // Act
        await Mediator.Send(new UpdateIncomeCommand(id, accountId, new(120, "EUR"), Date, "Bonus", null));

        // Assert
        (await FindAllocationOfIncomeAsync(id)).ShouldNotBeNull().ShouldSatisfyAllConditions(
            x => x.Total.ShouldBe(100),
            x => x.Date.ShouldBe(Date));
    }

    [Theory]
    [InlineData(99.99, "EUR")]
    [InlineData(100, "USD")]
    public async Task UpdateIncome_WhenStepsAreNotGiven_And_ValueDoesNotCoverTheAllocation_ShouldThrowDomainException(decimal amount, string currency)
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");
        var accountId = budget.Accounts.Single().Id;
        var id = await SeedIncomeAsync(accountId, amounts: new FundAmount(FundId(budget, "Food"), 100));

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() =>
            Mediator.Send(new UpdateIncomeCommand(id, accountId, new(amount, currency), Date, "Salary", null)));
        ex.Message.ShouldBe("Transaction has fund allocations; send a new allocation.");
    }

    [Fact]
    public async Task UpdateIncome_WhenAccountChanges_ShouldMoveIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");
        var otherAccountId = await SeedAccountAsync(budget.Id);
        var id = await SeedIncomeAsync(budget.Accounts.Single().Id, amounts: new FundAmount(FundId(budget, "Food"), 100));

        // Act
        await Mediator.Send(new UpdateIncomeCommand(id, otherAccountId, new(100, "EUR"), Date, "Salary", []));

        // Assert
        (await GetTransactionAsync(id)).AccountId.ShouldBe(otherAccountId);
    }

    [Fact]
    public async Task UpdateIncome_WhenTransactionIsInitialBalance_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();
        var accountId = budget.Accounts.Single().Id;
        var initialBalance = await DbContext.AccountTransactions.AsNoTracking().SingleAsync(x => x.AccountId == accountId);
        var command = new UpdateIncomeCommand(initialBalance.Id, accountId, new(70, "EUR"), initialBalance.Date, "Initial balance", []);

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(command));
        ex.Message.ShouldBe("Initial balance cannot be changed as an income or an expense.");
    }

    [Fact]
    public async Task UpdateIncome_WhenValueIsNegative_ShouldThrowValidationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");
        var accountId = budget.Accounts.Single().Id;
        var id = await SeedIncomeAsync(accountId, amounts: new FundAmount(FundId(budget, "Food"), 100));

        // Act & Assert
        var ex = await Should.ThrowAsync<ValidationException>(() =>
            Mediator.Send(new UpdateIncomeCommand(id, accountId, new(-100, "EUR"), Date, "Salary", [])));
        ex.Message.ShouldBe("Income amount must be greater than or equal zero.");
    }

    [Fact]
    public async Task UpdateIncome_WhenTransactionIsPartOfTransfer_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();
        var target = await SeedAccountAsync(budget.Id);
        var transferId = await Mediator.Send(new CreateAccountTransferCommand(budget.Accounts.Single().Id, target, new(100, "EUR"), Date, null));
        var transfer = await DbContext.AccountTransfers.AsNoTracking().SingleAsync(x => x.Id == transferId);

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() =>
            Mediator.Send(new UpdateIncomeCommand(transfer.IncomeId, target, new(500, "EUR"), Date, null, [])));
        ex.Message.ShouldBe("Transaction is part of a transfer and can only be changed through the transfer.");
    }

    [Fact]
    public async Task UpdateIncome_WhenIncomeBelongsToAnotherUser_ShouldThrowAuthorizationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var otherUsersBudget = await SeedBudgetAsync("Food");
        var id = await SeedIncomeAsync(otherUsersBudget.Accounts.Single().Id, amounts: new FundAmount(FundId(otherUsersBudget, "Food"), 100));

        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() =>
            Mediator.Send(new UpdateIncomeCommand(id, budget.Accounts.Single().Id, new(100, "EUR"), Date, "Salary", [])));
    }

    [Fact]
    public async Task UpdateIncome_WhenArchivedAccountIsReplaced_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");
        var accountId = budget.Accounts.Single().Id;
        var otherAccountId = await SeedAccountAsync(budget.Id);
        var id = await SeedIncomeAsync(accountId, amounts: new FundAmount(FundId(budget, "Food"), 100));
        await Mediator.Send(new UpdateAccountCommand(accountId, "Archived", IsArchived: true));

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() =>
            Mediator.Send(new UpdateIncomeCommand(id, otherAccountId, new(100, "EUR"), Date, "Salary", null)));
        ex.Message.ShouldBe("This operation is not allowed on an archived account.");
    }

    [Fact]
    public async Task UpdateIncome_WhenAllocatedFundIsArchived_And_StepsAreNotGiven_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");
        var accountId = budget.Accounts.Single().Id;
        var id = await SeedIncomeAsync(accountId, amounts: new FundAmount(FundId(budget, "Food"), 100));
        await ArchiveFundAsync(budget, "Food");

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() =>
            Mediator.Send(new UpdateIncomeCommand(id, accountId, new(100, "EUR"), Date, "Salary", null)));
        ex.Message.ShouldBe("This operation is not allowed on an archived fund.");
    }

    [Fact]
    public async Task UpdateIncome_WhenAllocatedFundIsArchived_And_StepsAreEmpty_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");
        var accountId = budget.Accounts.Single().Id;
        var id = await SeedIncomeAsync(accountId, amounts: new FundAmount(FundId(budget, "Food"), 100));
        await ArchiveFundAsync(budget, "Food");

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() =>
            Mediator.Send(new UpdateIncomeCommand(id, accountId, new(100, "EUR"), Date, "Salary", [])));
        ex.Message.ShouldBe("This operation is not allowed on an archived fund.");
    }

    [Fact]
    public async Task UpdateIncome_WhenExpenseWasPaidFromAnArchivedFund_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");
        var accountId = budget.Accounts.Single().Id;
        var id = await SeedExpenseAsync(accountId, FundId(budget, "Food"), 40);
        await ArchiveFundAsync(budget, "Food");

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() =>
            Mediator.Send(new UpdateIncomeCommand(id, accountId, new(100, "EUR"), Date, "Salary", [])));
        ex.Message.ShouldBe("This operation is not allowed on an archived fund.");
    }

    [Fact]
    public async Task UpdateIncome_WhenTransactionIsBookedByAPosition_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (budget, positionId) = await SeedBudgetWithPositionAsync();
        var cash = budget.Accounts.Single().Id;
        await ClosePositionAsync(positionId, 130);
        var bookedId = (await GetPositionAsync(positionId)).ResultId!.Value;

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() =>
            Mediator.Send(new UpdateIncomeCommand(bookedId, cash, new(1, "EUR"), Date, null, null)));
        ex.Message.ShouldBe("Transaction is the result of a closed investment and can only be changed through the investment.");
    }

    [Fact]
    public async Task UpdateIncome_WhenPositionIsGiven_ShouldLinkIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (budget, positionId) = await SeedBudgetWithPositionAsync();
        var cash = budget.Accounts.Single().Id;
        var id = await SeedIncomeAsync(cash, PositionDate, new FundAmount(FundId(budget, "Food"), 5));

        // Act
        await Mediator.Send(new UpdateIncomeCommand(id, cash, new(5, "EUR"), PositionDate, "Dividend", null, positionId));

        // Assert
        (await GetTransactionAsync(id)).PositionId.ShouldBe(positionId);
    }

    [Fact]
    public async Task UpdateIncome_WhenPositionIsNotGiven_ShouldRemoveTheLink()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (budget, positionId) = await SeedBudgetWithPositionAsync();
        var cash = budget.Accounts.Single().Id;
        var id = await SeedPayoutAsync(cash, positionId);

        // Act
        await Mediator.Send(new UpdateIncomeCommand(id, cash, new(5, "EUR"), PositionDate, "Dividend", null));

        // Assert
        (await GetTransactionAsync(id)).PositionId.ShouldBeNull();
    }

    [Fact]
    public async Task UpdateIncome_WhenPositionOfAnotherUser_ShouldThrowAuthorizationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (_, positionId) = await SeedBudgetWithPositionAsync();
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");
        var cash = budget.Accounts.Single().Id;
        var id = await SeedIncomeAsync(cash, PositionDate, new FundAmount(FundId(budget, "Food"), 5));

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() =>
            Mediator.Send(new UpdateIncomeCommand(id, cash, new(5, "EUR"), PositionDate, null, null, positionId)));
    }
}
