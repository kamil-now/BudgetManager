using BudgetManager.Application.Commands;
using BudgetManager.Application.Models;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Enums;
using BudgetManager.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class CreateIncomeTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private static readonly DateTimeOffset Date = new(2026, 5, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task CreateIncome_WhenCalled_ShouldCreateTransactionWithoutFund()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        var accountId = ledger.Accounts.Single().Id;

        // Act
        var id = await Mediator.Send(new CreateIncomeCommand(
            new(100, "EUR"), accountId, [new(FundId(ledger, "Food"), 0, AllocationStepType.Remainder)], Date, "Salary"));

        // Assert
        var income = await DbContext.AccountTransactions.AsNoTracking().SingleAsync(x => x.Id == id);
        income.ShouldSatisfyAllConditions(
            x => x.AccountId.ShouldBe(accountId),
            x => x.FundId.ShouldBeNull(),
            x => x.Value.ShouldBe(new Money(100, "EUR")),
            x => x.Date.ShouldBe(Date),
            x => x.Title.ShouldBe("Salary"));
    }

    [Fact]
    public async Task CreateIncome_WhenCalled_ShouldCreateOneAllocationOfTheIncome()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent");
        var food = FundId(ledger, "Food");
        var rent = FundId(ledger, "Rent");

        // Act
        var id = await Mediator.Send(new CreateIncomeCommand(
            new(300, "USD"),
            ledger.Accounts.Single().Id,
            [new(food, 0, AllocationStepType.Fixed, 120), new(rent, 1, AllocationStepType.Percent, 50), new(rent, 2, AllocationStepType.Remainder)],
            Date,
            "Salary"));

        // Assert
        var allocation = await FindAllocationOfIncomeAsync(id);
        allocation.ShouldNotBeNull().ShouldSatisfyAllConditions(
            x => x.LedgerId.ShouldBe(ledger.Id),
            x => x.Date.ShouldBe(Date),
            x => x.Currency.ShouldBe("USD"),
            x => x.Title.ShouldBeNull(),
            x => x.IsInitial.ShouldBeFalse(),
            x => x.Steps.Select(s => (s.FundId, s.Type, s.Value)).ShouldBe([
                (food, AllocationStepType.Fixed, 120m),
                (rent, AllocationStepType.Percent, 50m),
                (rent, AllocationStepType.Remainder, null)]),
            x => x.Transactions.Select(t => (t.FundId, t.Amount)).ShouldBe([(food, 120m), (rent, 90m), (rent, 90m)], ignoreOrder: true));
    }

    [Fact]
    public async Task CreateIncome_WhenAccountIsArchived_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        var accountId = await SeedAccountAsync(ledger.Id, isArchived: true);
        var command = new CreateIncomeCommand(new(100, "EUR"), accountId, [new(FundId(ledger, "Food"), 0, AllocationStepType.Remainder)], Date, "Salary");

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(command));
        ex.Message.ShouldBe("This operation is not allowed on an archived account.");
    }

    [Fact]
    public async Task CreateIncome_WhenFundIsArchived_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent");
        var budget = ledger.Budgets.Single();
        var food = FundId(ledger, "Food");
        await Mediator.Send(new UpdateBudgetCommand(budget.Id, budget.Name,
            [new UpdateFundDTO(food, "Food", IsArchived: true), new UpdateFundDTO(FundId(ledger, "Rent"), "Rent")]));
        var command = new CreateIncomeCommand(new(100, "EUR"), ledger.Accounts.Single().Id, [new(food, 0, AllocationStepType.Remainder)], Date, "Salary");

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(command));
        ex.Message.ShouldBe("This operation is not allowed on an archived fund.");
    }

    [Fact]
    public async Task CreateIncome_WhenStepsExceedIncome_ShouldThrowDomainExceptionAndCreateNothing()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        var accountId = ledger.Accounts.Single().Id;
        var food = FundId(ledger, "Food");
        var command = new CreateIncomeCommand(
            new(100, "EUR"), accountId, [new(food, 0, AllocationStepType.Fixed, 100.01m), new(food, 1, AllocationStepType.Remainder)], Date, "Salary");

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(command));
        ex.Message.ShouldBe("Amount 100 EUR is below the allocation's minimum of 100.01 EUR.");
        (await DbContext.AccountTransactions.AnyAsync(x => x.AccountId == accountId && !x.IsInitial)).ShouldBeFalse();
    }

    [Fact]
    public async Task CreateIncome_WhenStepsAreEmpty_ShouldCreateTransactionWithoutAllocation()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();

        // Act
        var id = await Mediator.Send(new CreateIncomeCommand(new(100, "EUR"), ledger.Accounts.Single().Id, [], Date, "Salary"));

        // Assert
        (await DbContext.AccountTransactions.AsNoTracking().SingleAsync(x => x.Id == id)).Value.ShouldBe(new Money(100, "EUR"));
        (await FindAllocationOfIncomeAsync(id)).ShouldBeNull();
    }

    [Fact]
    public async Task CreateIncome_WhenValueIsNegative_ShouldThrowValidationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();
        var command = new CreateIncomeCommand(new(-100, "EUR"), ledger.Accounts.Single().Id, [], Date, "Groceries");

        // Act & Assert
        var ex = await Should.ThrowAsync<ValidationException>(() => Mediator.Send(command));
        ex.Message.ShouldBe("Income amount must be greater than or equal zero.");
    }

    [Fact]
    public async Task CreateIncome_WhenFundBelongsToAnotherLedger_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        var otherLedger = await SeedLedgerAsync("Rent");
        var command = new CreateIncomeCommand(
            new(100, "EUR"), ledger.Accounts.Single().Id, [new(FundId(otherLedger, "Rent"), 0, AllocationStepType.Remainder)], Date, "Salary");

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(command));
        ex.Message.ShouldBe("Allocated funds must belong to a budget in the ledger.");
    }

    [Fact]
    public async Task CreateIncome_WhenFundBelongsToAnotherUser_ShouldThrowAuthorizationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var otherUsersLedger = await SeedLedgerAsync("Food");

        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();
        var command = new CreateIncomeCommand(
            new(100, "EUR"), ledger.Accounts.Single().Id, [new(FundId(otherUsersLedger, "Food"), 0, AllocationStepType.Remainder)], Date, "Salary");

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() => Mediator.Send(command));
    }
}
