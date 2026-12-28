using BudgetManager.Application.Commands;
using BudgetManager.Application.Validators;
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
}
