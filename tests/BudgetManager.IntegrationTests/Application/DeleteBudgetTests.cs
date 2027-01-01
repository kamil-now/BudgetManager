using BudgetManager.Application.Commands;
using BudgetManager.Application.Queries;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class DeleteBudgetTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    [Fact]
    public async Task DeleteBudget_WhenOwned_ShouldRemoveItWithAllItsRows()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budgetId = await SeedDataAsync();

        // Act
        await Mediator.Send(new DeleteBudgetCommand(budgetId));

        // Assert
        (await CountRowsAsync(budgetId)).ShouldBe(new RowCounts());
    }

    [Fact]
    public async Task DeleteBudget_WhenUserHasAnotherBudget_ShouldLeaveItUntouched()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var deleted = await SeedDataAsync();
        var kept = await SeedDataAsync();
        var before = await CountRowsAsync(kept);

        // Act
        await Mediator.Send(new DeleteBudgetCommand(deleted));

        // Assert
        (await CountRowsAsync(kept)).ShouldBe(before);
    }

    [Fact]
    public async Task DeleteBudget_WhenBudgetHasLayout_ShouldRemoveIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();
        await Mediator.Send(new UpdateDashboardCommand(budget.Id, UserPreferencesTestData.ThreeColumns));

        // Act
        await Mediator.Send(new DeleteBudgetCommand(budget.Id));

        // Assert
        (await Mediator.Send(new GetUserPreferencesQuery())).Dashboards.ShouldBeEmpty();
    }

    [Fact]
    public async Task DeleteBudget_WhenOfAnotherUser_ShouldThrowAuthorizationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budgetId = await SeedDataAsync();
        var before = await CountRowsAsync(budgetId);

        await MockAuthenticatedUserAsync();

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() => Mediator.Send(new DeleteBudgetCommand(budgetId)));
        (await CountRowsAsync(budgetId)).ShouldBe(before);
    }

    [Fact]
    public async Task DeleteBudget_WhenItIsTheSuccessor_ShouldReopenTheBudgetItReplaced()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (closed, successor) = await SeedClosedBudgetAsync();

        // Act
        await Mediator.Send(new DeleteBudgetCommand(successor));

        // Assert
        (await DbContext.Budgets.AsNoTracking().SingleAsync(x => x.Id == closed)).SuccessorId.ShouldBeNull();
    }

    [Fact]
    public async Task DeleteBudget_WhenClosed_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (closed, _) = await SeedClosedBudgetAsync();

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(new DeleteBudgetCommand(closed)));
        ex.Message.ShouldBe("This operation is not allowed on a closed budget.");
        (await DbContext.Budgets.AsNoTracking().AnyAsync(x => x.Id == closed)).ShouldBeTrue();
    }

    [Fact]
    public async Task DeleteBudget_WhenItHasPositionsWithALinkedIncome_ShouldRemoveThem()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (budget, open) = await SeedBudgetWithPositionAsync();
        var closed = await SeedPositionAsync(budget.Accounts.Single().Id, FundId(budget, "Food"));
        await ClosePositionAsync(closed, 130);
        await SeedPayoutAsync(budget.Accounts.Single().Id, closed);

        // Act
        await Mediator.Send(new DeleteBudgetCommand(budget.Id));

        // Assert
        (await DbContext.Positions.AnyAsync(x => x.Id == open || x.Id == closed)).ShouldBeFalse();
    }
}
