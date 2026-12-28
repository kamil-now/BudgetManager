using BudgetManager.Application.Commands;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class DeleteAllocationTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    [Fact]
    public async Task DeleteAllocation_WhenAllocationHasSeveralFunds_ShouldDeleteItWithItsStepsAndRows()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food", "Rent");
        var id = await SeedAllocationAsync(budget.Id, "EUR", DateTimeOffset.UtcNow, new(FundId(budget, "Food"), 20), new(FundId(budget, "Rent"), 30));

        // Act
        await Mediator.Send(new DeleteAllocationCommand(budget.Id, id));

        // Assert
        (await DbContext.Allocations.AnyAsync(x => x.Id == id)).ShouldBeFalse();
        (await DbContext.AllocationSteps.AnyAsync(x => x.AllocationId == id)).ShouldBeFalse();
        (await DbContext.FundTransactions.AnyAsync(x => x.AllocationId == id)).ShouldBeFalse();
    }

    [Fact]
    public async Task DeleteAllocation_WhenAllocationIsInitial_ShouldDeleteIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (budget, id) = await SeedBudgetWithInitialAllocationAsync();

        // Act
        await Mediator.Send(new DeleteAllocationCommand(budget.Id, id));

        // Assert
        (await DbContext.Allocations.AnyAsync(x => x.Id == id)).ShouldBeFalse();
    }

    [Fact]
    public async Task DeleteAllocation_WhenAllocationIsOfAnIncome_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");
        var incomeId = await SeedIncomeAsync(budget.Accounts.Single().Id, amounts: new FundAmount(FundId(budget, "Food"), 100));
        var allocation = (await FindAllocationOfIncomeAsync(incomeId)).ShouldNotBeNull();

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(new DeleteAllocationCommand(budget.Id, allocation.Id)));
        ex.Message.ShouldBe("Allocation of an income can only be changed through the income.");
    }

    [Fact]
    public async Task DeleteAllocation_WhenOneFundIsArchived_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food", "Rent");
        var id = await SeedAllocationAsync(budget.Id, "EUR", DateTimeOffset.UtcNow, new(FundId(budget, "Food"), 20), new(FundId(budget, "Rent"), 30));
        await ArchiveFundAsync(budget, "Rent");

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(new DeleteAllocationCommand(budget.Id, id)));
        ex.Message.ShouldBe("This operation is not allowed on an archived fund.");
    }

    [Fact]
    public async Task DeleteAllocation_WhenAllocationBelongsToAnotherUser_ShouldThrowAuthorizationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");
        var id = await SeedAllocationAsync(budget.Id, "EUR", DateTimeOffset.UtcNow, new FundAmount(FundId(budget, "Food"), 20));

        await MockAuthenticatedUserAsync();

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() => Mediator.Send(new DeleteAllocationCommand(budget.Id, id)));
    }
}
