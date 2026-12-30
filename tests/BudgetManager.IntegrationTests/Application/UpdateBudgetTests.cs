using BudgetManager.Application.Commands;
using BudgetManager.Application.Queries;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class UpdateBudgetTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    [Fact]
    public async Task UpdateBudget_WhenValid_ShouldRenameIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();

        // Act
        await Mediator.Send(new UpdateBudgetCommand(budget.Id, "Household"));

        // Assert
        (await Mediator.Send(new GetBudgetQuery(budget.Id))).Name.ShouldBe("Household");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(Constants.MaxNameLength + 1)]
    public async Task UpdateBudget_WhenNameLengthIsInvalid_ShouldThrowValidationException(int length)
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();

        // Act & Assert
        await Should.ThrowAsync<ValidationException>(() => Mediator.Send(new UpdateBudgetCommand(budget.Id, new string('a', length))));
    }

    [Fact]
    public async Task UpdateBudget_WhenOfAnotherUser_ShouldThrowAuthorizationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();

        await MockAuthenticatedUserAsync();

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() => Mediator.Send(new UpdateBudgetCommand(budget.Id, "Household")));
    }
}
