using BudgetManager.Application.Commands;
using BudgetManager.Application.Models;
using BudgetManager.Application.Queries;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Enums;
using BudgetManager.Domain.Models;
using Microsoft.EntityFrameworkCore;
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
        (await DbContext.Budgets.AnyAsync(x => x.Id == travel)).ShouldBeFalse();
        (await DbContext.Funds.AnyAsync(x => x.Id == flights)).ShouldBeFalse();
        (await DbContext.Budgets.AnyAsync(x => x.LedgerId == ledger.Id)).ShouldBeTrue();
    }

    [Fact]
    public async Task DeleteBudget_WhenAllocationUsesItsFund_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (ledger, travel) = await SeedWithTravelAsync();
        await SeedAllocationAsync(ledger.Id, "EUR", DateTimeOffset.UtcNow, new FundAmount(FundId(ledger, "Flights"), 30));

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(new DeleteBudgetCommand(travel)));
        ex.Message.ShouldBe("A fund used by an allocation cannot be deleted, archive it instead.");
        (await DbContext.Budgets.AnyAsync(x => x.Id == travel)).ShouldBeTrue();
    }

    [Fact]
    public async Task DeleteBudget_WhenItsFundPaidAnExpense_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (ledger, travel) = await SeedWithTravelAsync();
        await SeedExpenseAsync(ledger.Accounts.Single().Id, FundId(ledger, "Flights"), 30);

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(new DeleteBudgetCommand(travel)));
        ex.Message.ShouldBe("A fund used by an expense cannot be deleted, archive it instead.");
        (await DbContext.Budgets.AnyAsync(x => x.Id == travel)).ShouldBeTrue();
    }

    [Fact]
    public async Task DeleteBudget_WhenTemplateUsesItsFund_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (ledger, travel) = await SeedWithTravelAsync();
        await SeedTemplateAsync(ledger.Id, "Salary",
            new AllocationStepDTO(FundId(ledger, "Food"), 0, AllocationStepType.Fixed, 10),
            new AllocationStepDTO(FundId(ledger, "Flights"), 1, AllocationStepType.Remainder));

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(new DeleteBudgetCommand(travel)));
        ex.Message.ShouldBe("A fund used by an allocation template cannot be deleted, archive it instead.");
        (await DbContext.Budgets.AnyAsync(x => x.Id == travel)).ShouldBeTrue();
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
}
