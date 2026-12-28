using BudgetManager.Application.Commands;
using BudgetManager.Application.Models;
using BudgetManager.Application.Queries;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Enums;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

/// <summary>
/// Create, update, delete and get of a budget's allocation templates.
/// </summary>
public class AllocationTemplateTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    [Fact]
    public async Task CreateAllocationTemplate_WhenStepsUseSeveralFunds_ShouldCreateTemplate()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (budget, food, flights) = await SeedFundsAsync();

        // Act
        var id = await Mediator.Send(new CreateAllocationTemplateCommand(budget.Id, "Salary", [
            new(food, 0, AllocationStepType.Fixed, 500),
            new(flights, 1, AllocationStepType.Remainder)]));

        // Assert
        var template = (await Mediator.Send(new GetAllocationTemplatesQuery(budget.Id))).ShouldHaveSingleItem();
        template.Id.ShouldBe(id);
        template.Name.ShouldBe("Salary");
        template.MinimumAmount.ShouldBe(500);
    }

    [Fact]
    public async Task GetAllocationTemplates_WhenBudgetHasTemplate_ShouldReturnTheFundOfEveryStep()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (budget, food, flights) = await SeedFundsAsync();
        await SeedTemplateAsync(budget.Id, "Salary",
            new AllocationStepDTO(food, 0, AllocationStepType.Fixed, 500),
            new AllocationStepDTO(flights, 1, AllocationStepType.Remainder));

        // Act
        var template = (await Mediator.Send(new GetAllocationTemplatesQuery(budget.Id))).ShouldHaveSingleItem();

        // Assert
        template.Steps.Select(x => (x.FundId, x.FundName, x.Sequence, x.Type, x.Value)).ShouldBe([
            (food, "Food", 0, AllocationStepType.Fixed, 500m),
            (flights, "Flights", 1, AllocationStepType.Remainder, null)]);
    }

    [Fact]
    public async Task CreateAllocationTemplate_WhenFundIsArchived_ShouldCreateIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");
        await ArchiveFundAsync(budget, "Food");

        // Act
        await SeedTemplateAsync(budget.Id, "Salary", new AllocationStepDTO(FundId(budget, "Food"), 0, AllocationStepType.Remainder));

        // Assert
        (await Mediator.Send(new GetAllocationTemplatesQuery(budget.Id))).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task CreateAllocationTemplate_WhenNameIsTaken_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (budget, food, _) = await SeedFundsAsync();
        await SeedTemplateAsync(budget.Id, "Salary", new AllocationStepDTO(food, 0, AllocationStepType.Remainder));

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() =>
            SeedTemplateAsync(budget.Id, "Salary", new AllocationStepDTO(food, 0, AllocationStepType.Remainder)));
        ex.Message.ShouldBe("Allocation template with name Salary already exists in the budget.");
    }

    [Fact]
    public async Task CreateAllocationTemplate_WhenFundIsOfAnotherBudget_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (budget, _, _) = await SeedFundsAsync();
        var otherBudget = await SeedBudgetAsync();

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => SeedTemplateAsync(
            budget.Id, "Salary", new AllocationStepDTO(FundId(otherBudget, "Food"), 0, AllocationStepType.Remainder)));
        ex.Message.ShouldBe("Allocated funds must belong to the budget.");
    }

    [Fact]
    public async Task UpdateAllocationTemplate_WhenFundIsOfAnotherBudget_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (budget, food, _) = await SeedFundsAsync();
        var otherBudget = await SeedBudgetAsync();
        var id = await SeedTemplateAsync(budget.Id, "Salary", new AllocationStepDTO(food, 0, AllocationStepType.Remainder));

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(new UpdateAllocationTemplateCommand(
            id, "Salary", [new(FundId(otherBudget, "Food"), 0, AllocationStepType.Remainder)])));
        ex.Message.ShouldBe("Allocated funds must belong to the budget.");
    }

    [Fact]
    public async Task CreateAllocationTemplate_WhenStepsAreEmpty_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (budget, _, _) = await SeedFundsAsync();

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => SeedTemplateAsync(budget.Id, "Salary"));
        ex.Message.ShouldBe("Allocation steps cannot be empty.");
    }

    [Fact]
    public async Task CreateAllocationTemplate_WhenBudgetBelongsToAnotherUser_ShouldThrowAuthorizationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (budget, food, _) = await SeedFundsAsync();

        await MockAuthenticatedUserAsync();

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() =>
            SeedTemplateAsync(budget.Id, "Salary", new AllocationStepDTO(food, 0, AllocationStepType.Remainder)));
    }

    [Fact]
    public async Task UpdateAllocationTemplate_WhenValid_ShouldRenameItAndReplaceItsSteps()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (budget, food, flights) = await SeedFundsAsync();
        var id = await SeedTemplateAsync(budget.Id, "Salary", new AllocationStepDTO(food, 0, AllocationStepType.Remainder));

        // Act
        await Mediator.Send(new UpdateAllocationTemplateCommand(id, "Bonus", [
            new(flights, 0, AllocationStepType.Remainder)]));

        // Assert
        var template = (await Mediator.Send(new GetAllocationTemplatesQuery(budget.Id))).ShouldHaveSingleItem();
        template.Name.ShouldBe("Bonus");
        template.Steps.ShouldHaveSingleItem().FundId.ShouldBe(flights);
    }

    [Fact]
    public async Task DeleteAllocationTemplate_WhenItExists_ShouldDeleteIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (budget, food, _) = await SeedFundsAsync();
        var id = await SeedTemplateAsync(budget.Id, "Salary", new AllocationStepDTO(food, 0, AllocationStepType.Remainder));

        // Act
        await Mediator.Send(new DeleteAllocationTemplateCommand(budget.Id, id));

        // Assert
        (await Mediator.Send(new GetAllocationTemplatesQuery(budget.Id))).ShouldBeEmpty();
    }

    [Fact]
    public async Task GetAllocationTemplates_WhenBudgetBelongsToAnotherUser_ShouldThrowAuthorizationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (budget, _, _) = await SeedFundsAsync();

        await MockAuthenticatedUserAsync();

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() => Mediator.Send(new GetAllocationTemplatesQuery(budget.Id)));
    }

    /// <summary>
    /// A budget of the current user with the funds Food, Rent, Flights and Hotels; returns the ids of Food and Flights.
    /// </summary>
    private async Task<(BudgetDTO Budget, Guid Food, Guid Flights)> SeedFundsAsync()
    {
        var budget = await SeedBudgetAsync("Food", "Rent", "Flights", "Hotels");
        return (budget, FundId(budget, "Food"), FundId(budget, "Flights"));
    }
}
