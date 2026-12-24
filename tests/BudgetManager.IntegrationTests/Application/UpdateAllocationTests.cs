using BudgetManager.Application.Commands;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Enums;
using BudgetManager.Domain.Models;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class UpdateAllocationTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private static readonly DateTimeOffset Date = new(2026, 4, 2, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task UpdateAllocation_WhenCalled_ShouldReplaceItsValues()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        var food = FundId(ledger, "Food");
        var id = await SeedAllocationAsync(ledger.Id, "EUR", Date, new FundAmount(food, 100));

        // Act
        await Mediator.Send(new UpdateAllocationCommand(id, "USD", 50, [new(food, 0, AllocationStepType.Remainder)], Date.AddDays(1), "Groceries"));

        // Assert
        var allocation = await GetAllocationAsync(id);
        allocation.ShouldSatisfyAllConditions(
            x => x.Currency.ShouldBe("USD"),
            x => x.Total.ShouldBe(50),
            x => x.Date.ShouldBe(Date.AddDays(1)),
            x => x.Title.ShouldBe("Groceries"));
    }

    [Fact]
    public async Task UpdateAllocation_WhenStepsChange_ShouldReplaceStepsAndRows()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent");
        var food = FundId(ledger, "Food");
        var rent = FundId(ledger, "Rent");
        var id = await SeedAllocationAsync(ledger.Id, "EUR", Date, new FundAmount(food, 100));

        // Act
        await Mediator.Send(new UpdateAllocationCommand(id, "EUR", 100,
            [new(rent, 0, AllocationStepType.Percent, 25), new(food, 1, AllocationStepType.Remainder)], Date));

        // Assert
        var allocation = await GetAllocationAsync(id);
        allocation.ShouldSatisfyAllConditions(
            x => x.Steps.Select(s => (s.FundId, s.Type, s.Value)).ShouldBe([
                (rent, AllocationStepType.Percent, 25m),
                (food, AllocationStepType.Remainder, null)]),
            x => x.Transactions.Select(t => (t.FundId, t.Amount)).ShouldBe([(rent, 25m), (food, 75m)], ignoreOrder: true));
    }

    [Fact]
    public async Task UpdateAllocation_WhenAmountChanges_ShouldMoveTheDifferenceFromUnallocated()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        var food = FundId(ledger, "Food");
        await SeedAccountAsync(ledger.Id, initialBalance: 100);
        var id = await SeedAllocationAsync(ledger.Id, "EUR", Date, new FundAmount(food, 80));

        // Act
        await Mediator.Send(new UpdateAllocationCommand(id, "EUR", 120, [new(food, 0, AllocationStepType.Remainder)], Date));

        // Assert
        (await UnallocatedAsync(ledger.Id)).ShouldBe(-20);
    }

    [Fact]
    public async Task UpdateAllocation_WhenStepsMoveMoneyBetweenFunds_ShouldReplaceRows()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent");
        var food = FundId(ledger, "Food");
        var rent = FundId(ledger, "Rent");
        var id = await SeedAllocationAsync(ledger.Id, "EUR", Date, new(food, -10), new(rent, 10));

        // Act
        await Mediator.Send(new UpdateAllocationCommand(id, "EUR", 0,
            [new(food, 0, AllocationStepType.Fixed, -30), new(rent, 1, AllocationStepType.Fixed, 30)], Date));

        // Assert
        (await GetAllocationAsync(id)).Transactions.Select(x => (x.FundId, x.Amount)).ShouldBe([(food, -30m), (rent, 30m)], ignoreOrder: true);
    }

    [Fact]
    public async Task UpdateAllocation_WhenArchivedFundIsLeftOut_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent");
        var id = await SeedAllocationAsync(ledger.Id, "EUR", Date, new FundAmount(FundId(ledger, "Food"), 100));
        await ArchiveFundAsync(ledger, "Food");

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() =>
            Mediator.Send(new UpdateAllocationCommand(id, "EUR", 100, [new(FundId(ledger, "Rent"), 0, AllocationStepType.Remainder)], Date)));
        ex.Message.ShouldBe("This operation is not allowed on an archived fund.");
    }

    [Fact]
    public async Task UpdateAllocation_WhenAllocationIsInitial_ShouldStayInitial()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (ledger, id) = await SeedLedgerWithInitialAllocationAsync();

        // Act
        await Mediator.Send(new UpdateAllocationCommand(id, "EUR", 100,
            [new(FundId(ledger, "Food"), 0, AllocationStepType.Fixed, 30), new(FundId(ledger, "Rent"), 1, AllocationStepType.Remainder)], default));

        // Assert
        var allocation = await GetAllocationAsync(id);
        allocation.ShouldSatisfyAllConditions(
            x => x.IsInitial.ShouldBeTrue(),
            x => x.Transactions.Select(t => t.Amount).ShouldBe([30m, 70m], ignoreOrder: true));
    }

    [Fact]
    public async Task UpdateAllocation_WhenAllocationIsInitial_And_DateChanges_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (ledger, id) = await SeedLedgerWithInitialAllocationAsync();
        var command = new UpdateAllocationCommand(id, "EUR", 100, [new(FundId(ledger, "Food"), 0, AllocationStepType.Remainder)], Date);

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(command));
        ex.Message.ShouldBe("Initial allocation date cannot be changed.");
    }

    [Fact]
    public async Task UpdateAllocation_WhenAllocationIsOfAnIncome_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        var food = FundId(ledger, "Food");
        var incomeId = await SeedIncomeAsync(ledger.Accounts.Single().Id, amounts: new FundAmount(food, 100));
        var allocation = (await FindAllocationOfIncomeAsync(incomeId)).ShouldNotBeNull();
        var command = new UpdateAllocationCommand(allocation.Id, "EUR", 10, [new(food, 0, AllocationStepType.Remainder)], Date);

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(command));
        ex.Message.ShouldBe("Allocation of an income can only be changed through the income.");
    }

    [Fact]
    public async Task UpdateAllocation_WhenAmountIsBelowMinimum_ShouldThrowDomainExceptionAndKeepRows()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        var food = FundId(ledger, "Food");
        var id = await SeedAllocationAsync(ledger.Id, "EUR", Date, new FundAmount(food, 50));
        var command = new UpdateAllocationCommand(id, "EUR", 99,
            [new(food, 0, AllocationStepType.Fixed, 100), new(food, 1, AllocationStepType.Remainder)], Date);

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(command));
        ex.Message.ShouldBe("Amount 99 EUR is below the allocation's minimum of 100 EUR.");
        (await GetAllocationAsync(id)).Total.ShouldBe(50);
    }

    [Fact]
    public async Task UpdateAllocation_WhenAmountIsNotValid_ShouldThrowValidationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        var food = FundId(ledger, "Food");
        var id = await SeedAllocationAsync(ledger.Id, "EUR", Date, new FundAmount(food, 50));
        var command = new UpdateAllocationCommand(id, "EUR", 1.234m, [new(food, 0, AllocationStepType.Remainder)], Date);

        // Act & Assert
        await Should.ThrowAsync<ValidationException>(() => Mediator.Send(command));
    }

    [Fact]
    public async Task UpdateAllocation_WhenAllocationBelongsToAnotherUser_ShouldThrowAuthorizationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var otherUsersLedger = await SeedLedgerAsync("Food");
        var food = FundId(otherUsersLedger, "Food");
        var id = await SeedAllocationAsync(otherUsersLedger.Id, "EUR", Date, new FundAmount(food, 50));

        await MockAuthenticatedUserAsync();
        var command = new UpdateAllocationCommand(id, "EUR", 10, [new(food, 0, AllocationStepType.Remainder)], Date);

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() => Mediator.Send(command));
    }

    [Fact]
    public async Task UpdateAllocation_WhenFundBelongsToAnotherUser_ShouldThrowAuthorizationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var otherUsersLedger = await SeedLedgerAsync("Food");

        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Rent");
        var id = await SeedAllocationAsync(ledger.Id, "EUR", Date, new FundAmount(FundId(ledger, "Rent"), 50));
        var command = new UpdateAllocationCommand(id, "EUR", 10, [new(FundId(otherUsersLedger, "Food"), 0, AllocationStepType.Remainder)], Date);

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() => Mediator.Send(command));
    }
}
