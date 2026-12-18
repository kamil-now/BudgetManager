using BudgetManager.Application.Commands;
using BudgetManager.Application.Models;
using BudgetManager.Application.Queries;
using BudgetManager.Application.Validators;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Enums;
using BudgetManager.Domain.Models;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class DeleteBudgetTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    [Fact]
    public async Task DeleteBudget_WhenBudgetExists_ShouldDeleteBudgetAndItsFunds()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (ledger, travel) = await SeedWithTravelAsync();
        var flights = FundId(ledger, "Flights");

        // Act
        await Mediator.Send(new DeleteBudgetCommand(travel));

        // Assert
        (await EntityStore.ExistsAsync<Budget>(x => x.Id == travel)).ShouldBeFalse();
        (await EntityStore.ExistsAsync<Fund>(x => x.Id == flights)).ShouldBeFalse();
        (await EntityStore.ExistsAsync<Budget>(x => x.LedgerId == ledger.Id)).ShouldBeTrue();
    }

    [Fact]
    public async Task DeleteBudget_WhenFundsHoldMoney_ShouldLeaveTheMoneyUnallocated()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (ledger, travel) = await SeedWithTravelAsync();
        await IncomeAsync(ledger, 100);
        await SeedAllocationAsync(ledger.Id, "EUR", DateTimeOffset.UtcNow, new(FundId(ledger, "Flights"), 30), new(FundId(ledger, "Food"), 20));

        // Act
        await Mediator.Send(new DeleteBudgetCommand(travel));

        // Assert
        (await UnallocatedAsync(ledger.Id)).ShouldBe(80);
    }

    [Fact]
    public async Task DeleteBudget_WhenAllocationHasRowsOnlyInItsFunds_ShouldDeleteTheAllocation()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (ledger, travel) = await SeedWithTravelAsync();
        await IncomeAsync(ledger, 100);
        var allocation = await SeedAllocationAsync(ledger.Id, "EUR", DateTimeOffset.UtcNow, new FundAmount(FundId(ledger, "Flights"), 30));

        // Act
        await Mediator.Send(new DeleteBudgetCommand(travel));

        // Assert
        (await EntityStore.ExistsAsync<Allocation>(x => x.Id == allocation)).ShouldBeFalse();
    }

    [Fact]
    public async Task DeleteBudget_WhenAllocationHasRowsInOtherFunds_ShouldKeepTheOtherRows()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (ledger, travel) = await SeedWithTravelAsync();
        var food = FundId(ledger, "Food");
        await IncomeAsync(ledger, 100);
        var allocation = await SeedAllocationAsync(ledger.Id, "EUR", DateTimeOffset.UtcNow, new(FundId(ledger, "Flights"), 30), new(food, 20));

        // Act
        await Mediator.Send(new DeleteBudgetCommand(travel));

        // Assert
        var rows = await EntityStore.GetAsync<FundTransaction>(x => x.AllocationId == allocation);
        rows.ShouldHaveSingleItem().FundId.ShouldBe(food);
    }

    [Fact]
    public async Task DeleteBudget_WhenItsFundPaidAnExpense_ShouldKeepTheExpenseWithoutFund()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (ledger, travel) = await SeedWithTravelAsync();
        var expense = await Mediator.Send(new CreateAccountTransactionCommand(
            ledger.Accounts.Single().Id, new(-30, "EUR"), DateTimeOffset.UtcNow, "Flight", FundId: FundId(ledger, "Flights")));

        // Act
        await Mediator.Send(new DeleteBudgetCommand(travel));

        // Assert
        (await EntityStore.GetAsync<AccountTransaction>(expense)).FundId.ShouldBeNull();
    }

    [Fact]
    public async Task DeleteBudget_WhenTemplateUsesItsFund_ShouldThrowValidationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (ledger, travel) = await SeedWithTravelAsync();
        await CreateTemplateAsync(ledger.Id, "Salary",
            new AllocationStepDTO(FundId(ledger, "Food"), 0, AllocationType.Fixed, 10),
            new AllocationStepDTO(FundId(ledger, "Flights"), 1, AllocationType.Remainder));

        // Act & Assert
        await Should.ThrowAsync<ValidationException>(() => Mediator.Send(new DeleteBudgetCommand(travel)));
        (await EntityStore.ExistsAsync<Budget>(x => x.Id == travel)).ShouldBeTrue();
    }

    [Fact]
    public async Task DeleteBudget_WhenBudgetIsOfAnotherUser_ShouldThrowAuthorizationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (_, travel) = await SeedWithTravelAsync();

        await MockAuthenticatedUserAsync();

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() => Mediator.Send(new DeleteBudgetCommand(travel)));
    }

    /// <summary>
    /// A ledger of the current user with "Budget" (funds Food and Rent) and "Travel" (fund Flights); returns the id of "Travel".
    /// </summary>
    private async Task<(LedgerDTO Ledger, Guid Travel)> SeedWithTravelAsync()
    {
        var seeded = await SeedLedgerAsync("Food", "Rent");
        var travel = await Mediator.Send(new CreateBudgetCommand(seeded.Id, "Travel", [new("Flights")]));
        return (await Mediator.Send(new GetLedgerQuery(seeded.Id)), travel);
    }

    private Task<Guid> IncomeAsync(LedgerDTO ledger, decimal amount)
        => Mediator.Send(new CreateAccountTransactionCommand(ledger.Accounts.Single().Id, new(amount, "EUR"), DateTimeOffset.UtcNow, "Salary"));
}
