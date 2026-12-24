using BudgetManager.Application.Commands;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Enums;
using BudgetManager.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class CreateAllocationTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private static readonly DateTimeOffset Date = new(2026, 4, 2, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task CreateAllocation_WhenCalled_ShouldCreateAllocationOfTheLedger()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");

        // Act
        var id = await Mediator.Send(new CreateAllocationCommand(
            ledger.Id, 100, "EUR", [new(FundId(ledger, "Food"), 0, AllocationStepType.Remainder)], Date, "Bonus"));

        // Assert
        var allocation = await GetAllocationAsync(id);
        allocation.ShouldSatisfyAllConditions(
            x => x.LedgerId.ShouldBe(ledger.Id),
            x => x.Currency.ShouldBe("EUR"),
            x => x.Total.ShouldBe(100),
            x => x.Date.ShouldBe(Date),
            x => x.Title.ShouldBe("Bonus"),
            x => x.IncomeId.ShouldBeNull(),
            x => x.IsInitial.ShouldBeFalse());
    }

    [Fact]
    public async Task CreateAllocation_WhenStepsAreNotInOrder_ShouldRunThemBySequence()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent");
        var food = FundId(ledger, "Food");
        var rent = FundId(ledger, "Rent");

        // Act
        var id = await Mediator.Send(new CreateAllocationCommand(ledger.Id, 300, "EUR",
        [
            new(rent, 2, AllocationStepType.Remainder),
            new(food, 0, AllocationStepType.Fixed, 120),
            new(rent, 1, AllocationStepType.Percent, 25)
        ]));

        // Assert
        var allocation = await GetAllocationAsync(id);
        allocation.ShouldSatisfyAllConditions(
            x => x.Steps.Select(s => (s.FundId, s.Sequence, s.Type, s.Value)).ShouldBe([
                (food, 0, AllocationStepType.Fixed, 120m),
                (rent, 1, AllocationStepType.Percent, 25m),
                (rent, 2, AllocationStepType.Remainder, null)]),
            x => x.Transactions.Select(t => (t.FundId, t.Amount)).ShouldBe([(food, 120m), (rent, 45m), (rent, 135m)], ignoreOrder: true));
    }

    [Fact]
    public async Task CreateAllocation_WhenNothingIsLeftForTheRemainder_ShouldCreateNoRowForIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent");
        var food = FundId(ledger, "Food");

        // Act
        var id = await Mediator.Send(new CreateAllocationCommand(ledger.Id, 100, "EUR",
            [new(food, 0, AllocationStepType.Fixed, 100), new(FundId(ledger, "Rent"), 1, AllocationStepType.Remainder)]));

        // Assert
        (await GetAllocationAsync(id)).Transactions.ShouldHaveSingleItem().FundId.ShouldBe(food);
    }

    [Fact]
    public async Task CreateAllocation_WhenStepsAreZero_ShouldGiveEverythingToTheRemainder()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent");
        var food = FundId(ledger, "Food");
        var rent = FundId(ledger, "Rent");

        // Act
        var id = await Mediator.Send(new CreateAllocationCommand(ledger.Id, 100, "EUR",
        [
            new(food, 0, AllocationStepType.Fixed, 0),
            new(food, 1, AllocationStepType.Percent, 0),
            new(rent, 2, AllocationStepType.Remainder)
        ]));

        // Assert
        (await GetAllocationAsync(id)).Transactions.Select(x => (x.FundId, x.Amount)).ShouldBe([(rent, 100m)]);
    }

    [Fact]
    public async Task CreateAllocation_WhenAmountExceedsUnallocated_ShouldAllocateItAndLeaveUnallocatedNegative()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        await SeedAccountAsync(ledger.Id, initialBalance: 100);

        // Act
        await Mediator.Send(new CreateAllocationCommand(ledger.Id, 150, "EUR", [new(FundId(ledger, "Food"), 0, AllocationStepType.Remainder)]));

        // Assert
        (await UnallocatedAsync(ledger.Id)).ShouldBe(-50);
    }

    [Fact]
    public async Task CreateAllocation_WhenDateIsOmitted_ShouldDateItTodayAtUtcMidnight()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        var today = new DateTimeOffset(DateTime.UtcNow.Date, TimeSpan.Zero);

        // Act
        var id = await Mediator.Send(new CreateAllocationCommand(ledger.Id, 10, "EUR", [new(FundId(ledger, "Food"), 0, AllocationStepType.Remainder)]));

        // Assert
        (await GetAllocationAsync(id)).Date.ShouldBe(today);
    }

    [Fact]
    public async Task CreateAllocation_WhenStepsMoveMoneyBetweenFunds_ShouldTakeFromOneAndGiveToTheOther()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent");
        var food = FundId(ledger, "Food");
        var rent = FundId(ledger, "Rent");
        await SeedIncomeAsync(ledger.Accounts.Single().Id, amounts: new FundAmount(food, 100));

        // Act
        await Mediator.Send(new CreateAllocationCommand(ledger.Id, 0, "EUR",
            [new(food, 0, AllocationStepType.Fixed, -40), new(rent, 1, AllocationStepType.Fixed, 40)]));

        // Assert
        (await FundBalanceAsync(ledger.Id, food)).ShouldBe(60);
        (await FundBalanceAsync(ledger.Id, rent)).ShouldBe(40);
        (await UnallocatedAsync(ledger.Id)).ShouldBe(0);
    }

    [Fact]
    public async Task CreateAllocation_WhenStepTakesMoneyBackOutOfAFund_ShouldMakeItUnallocatedAgain()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        var food = FundId(ledger, "Food");
        await SeedIncomeAsync(ledger.Accounts.Single().Id, amounts: new FundAmount(food, 100));

        // Act
        await Mediator.Send(new CreateAllocationCommand(ledger.Id, -25, "EUR", [new(food, 0, AllocationStepType.Fixed, -25)]));

        // Assert
        (await UnallocatedAsync(ledger.Id)).ShouldBe(25);
    }

    [Fact]
    public async Task CreateAllocation_WhenStepTakesMoneyOutOfAnArchivedFund_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent");
        var food = FundId(ledger, "Food");
        await SeedIncomeAsync(ledger.Accounts.Single().Id, amounts: new FundAmount(food, 100));
        await ArchiveFundAsync(ledger, "Food");
        var command = new CreateAllocationCommand(ledger.Id, 0, "EUR",
            [new(food, 0, AllocationStepType.Fixed, -100), new(FundId(ledger, "Rent"), 1, AllocationStepType.Fixed, 100)]);

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(command));
        ex.Message.ShouldBe("This operation is not allowed on an archived fund.");
    }

    [Fact]
    public async Task CreateAllocation_WhenFundIsArchived_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        await ArchiveFundAsync(ledger, "Food");
        var command = new CreateAllocationCommand(ledger.Id, 10, "EUR", [new(FundId(ledger, "Food"), 0, AllocationStepType.Remainder)]);

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(command));
        ex.Message.ShouldBe("This operation is not allowed on an archived fund.");
    }

    [Fact]
    public async Task CreateAllocation_WhenFixedStepsExceedAmount_ShouldThrowDomainExceptionAndAllocateNothing()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        var food = FundId(ledger, "Food");
        var command = new CreateAllocationCommand(ledger.Id, 100, "EUR",
            [new(food, 0, AllocationStepType.Fixed, 110), new(food, 1, AllocationStepType.Remainder)]);

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(command));
        ex.Message.ShouldBe("Amount 100 EUR is below the allocation's minimum of 110 EUR.");
        (await DbContext.Allocations.AnyAsync(x => x.LedgerId == ledger.Id)).ShouldBeFalse();
    }

    [Fact]
    public async Task CreateAllocation_WhenAmountIsZero_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        var command = new CreateAllocationCommand(ledger.Id, 0, "EUR", [new(FundId(ledger, "Food"), 0, AllocationStepType.Remainder)]);

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(command));
        ex.Message.ShouldBe("Allocation does not allocate anything to funds.");
    }

    [Fact]
    public async Task CreateAllocation_WhenFundBelongsToAnotherLedger_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        var otherLedger = await SeedLedgerAsync("Rent");
        var command = new CreateAllocationCommand(ledger.Id, 10, "EUR", [new(FundId(otherLedger, "Rent"), 0, AllocationStepType.Remainder)]);

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(command));
        ex.Message.ShouldBe("Allocated funds must belong to a budget in the ledger.");
    }

    [Fact]
    public async Task CreateAllocation_WhenLedgerBelongsToAnotherUser_ShouldThrowAuthorizationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var otherUsersLedger = await SeedLedgerAsync("Food");

        await MockAuthenticatedUserAsync();
        var command = new CreateAllocationCommand(otherUsersLedger.Id, 10, "EUR", [new(FundId(otherUsersLedger, "Food"), 0, AllocationStepType.Remainder)]);

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() => Mediator.Send(command));
    }

    [Fact]
    public async Task CreateAllocation_WhenFundBelongsToAnotherUser_ShouldThrowAuthorizationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var otherUsersLedger = await SeedLedgerAsync("Food");

        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();
        var command = new CreateAllocationCommand(ledger.Id, 10, "EUR", [new(FundId(otherUsersLedger, "Food"), 0, AllocationStepType.Remainder)]);

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() => Mediator.Send(command));
    }

    public sealed class InvalidCommands : TheoryData<string, decimal, string?, string>
    {
        public InvalidCommands()
        {
            Add("EU", 10, null, "Currency value 'EU' is not a valid currency code.");
            Add("EUR", 1.234m, null, $"Amount value '{1.234m}' cannot have more than {Constants.MoneyDecimalPlaces} decimal places.");
            Add("EUR", 10, new string('x', Constants.MaxTitleLength + 1), $"Title value is too long. Max length is {Constants.MaxTitleLength}.");
        }
    }

    [Theory]
    [ClassData(typeof(InvalidCommands))]
    public async Task CreateAllocation_WhenCommandIsInvalid_ShouldThrowValidationException(string currency, decimal amount, string? title, string expectedError)
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        var command = new CreateAllocationCommand(ledger.Id, amount, currency, [new(FundId(ledger, "Food"), 0, AllocationStepType.Remainder)], Title: title);

        // Act & Assert
        var ex = await Should.ThrowAsync<ValidationException>(() => Mediator.Send(command));
        ex.Message.ShouldBe(expectedError);
    }

    [Fact]
    public async Task CreateAllocation_WhenStepsAreEmpty_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(new CreateAllocationCommand(ledger.Id, 10, "EUR", [])));
        ex.Message.ShouldBe("Allocation steps cannot be empty.");
    }
}
