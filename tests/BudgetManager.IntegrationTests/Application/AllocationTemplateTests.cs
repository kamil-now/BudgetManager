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
/// Create, update, delete and get of a ledger's allocation templates.
/// </summary>
public class AllocationTemplateTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    [Fact]
    public async Task CreateAllocationTemplate_WhenStepsUseFundsOfSeveralBudgets_ShouldCreateTemplate()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (ledger, food, flights) = await SeedTwoBudgetsAsync();

        // Act
        var id = await Mediator.Send(new CreateAllocationTemplateCommand(ledger.Id, "Salary", [
            new(food, 0, AllocationStepType.Fixed, 500),
            new(flights, 1, AllocationStepType.Remainder)]));

        // Assert
        var template = (await Mediator.Send(new GetAllocationTemplatesQuery(ledger.Id))).ShouldHaveSingleItem();
        template.Id.ShouldBe(id);
        template.Name.ShouldBe("Salary");
        template.MinimumAmount.ShouldBe(500);
    }

    [Fact]
    public async Task GetAllocationTemplates_WhenLedgerHasTemplate_ShouldReturnTheFundOfEveryStep()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (ledger, food, flights) = await SeedTwoBudgetsAsync();
        await SeedTemplateAsync(ledger.Id, "Salary",
            new AllocationStepDTO(food, 0, AllocationStepType.Fixed, 500),
            new AllocationStepDTO(flights, 1, AllocationStepType.Remainder));

        // Act
        var template = (await Mediator.Send(new GetAllocationTemplatesQuery(ledger.Id))).ShouldHaveSingleItem();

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
        var ledger = await SeedLedgerAsync("Food");
        await ArchiveFundAsync(ledger, "Food");

        // Act
        await SeedTemplateAsync(ledger.Id, "Salary", new AllocationStepDTO(FundId(ledger, "Food"), 0, AllocationStepType.Remainder));

        // Assert
        (await Mediator.Send(new GetAllocationTemplatesQuery(ledger.Id))).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task CreateAllocationTemplate_WhenNameIsTaken_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (ledger, food, _) = await SeedTwoBudgetsAsync();
        await SeedTemplateAsync(ledger.Id, "Salary", new AllocationStepDTO(food, 0, AllocationStepType.Remainder));

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() =>
            SeedTemplateAsync(ledger.Id, "Salary", new AllocationStepDTO(food, 0, AllocationStepType.Remainder)));
        ex.Message.ShouldBe("Allocation template with name Salary already exists in the ledger.");
    }

    [Fact]
    public async Task CreateAllocationTemplate_WhenFundIsOfAnotherLedger_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (ledger, _, _) = await SeedTwoBudgetsAsync();
        var otherLedger = await SeedLedgerAsync();

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => SeedTemplateAsync(
            ledger.Id, "Salary", new AllocationStepDTO(FundId(otherLedger, "Food"), 0, AllocationStepType.Remainder)));
        ex.Message.ShouldBe("Allocated funds must belong to a budget in the ledger.");
    }

    [Fact]
    public async Task UpdateAllocationTemplate_WhenFundIsOfAnotherLedger_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (ledger, food, _) = await SeedTwoBudgetsAsync();
        var otherLedger = await SeedLedgerAsync();
        var id = await SeedTemplateAsync(ledger.Id, "Salary", new AllocationStepDTO(food, 0, AllocationStepType.Remainder));

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(new UpdateAllocationTemplateCommand(
            id, "Salary", [new(FundId(otherLedger, "Food"), 0, AllocationStepType.Remainder)])));
        ex.Message.ShouldBe("Allocated funds must belong to a budget in the ledger.");
    }

    [Fact]
    public async Task CreateAllocationTemplate_WhenStepsAreEmpty_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (ledger, _, _) = await SeedTwoBudgetsAsync();

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => SeedTemplateAsync(ledger.Id, "Salary"));
        ex.Message.ShouldBe("Allocation steps cannot be empty.");
    }

    [Fact]
    public async Task CreateAllocationTemplate_WhenLedgerBelongsToAnotherUser_ShouldThrowAuthorizationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (ledger, food, _) = await SeedTwoBudgetsAsync();

        await MockAuthenticatedUserAsync();

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() =>
            SeedTemplateAsync(ledger.Id, "Salary", new AllocationStepDTO(food, 0, AllocationStepType.Remainder)));
    }

    [Fact]
    public async Task UpdateAllocationTemplate_WhenValid_ShouldRenameItAndReplaceItsSteps()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (ledger, food, flights) = await SeedTwoBudgetsAsync();
        var id = await SeedTemplateAsync(ledger.Id, "Salary", new AllocationStepDTO(food, 0, AllocationStepType.Remainder));

        // Act
        await Mediator.Send(new UpdateAllocationTemplateCommand(id, "Bonus", [
            new(flights, 0, AllocationStepType.Remainder)]));

        // Assert
        var template = (await Mediator.Send(new GetAllocationTemplatesQuery(ledger.Id))).ShouldHaveSingleItem();
        template.Name.ShouldBe("Bonus");
        template.Steps.ShouldHaveSingleItem().FundId.ShouldBe(flights);
    }

    [Fact]
    public async Task DeleteAllocationTemplate_WhenItExists_ShouldDeleteIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (ledger, food, _) = await SeedTwoBudgetsAsync();
        var id = await SeedTemplateAsync(ledger.Id, "Salary", new AllocationStepDTO(food, 0, AllocationStepType.Remainder));

        // Act
        await Mediator.Send(new DeleteAllocationTemplateCommand(ledger.Id, id));

        // Assert
        (await Mediator.Send(new GetAllocationTemplatesQuery(ledger.Id))).ShouldBeEmpty();
    }

    [Fact]
    public async Task GetAllocationTemplates_WhenLedgerBelongsToAnotherUser_ShouldThrowAuthorizationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (ledger, _, _) = await SeedTwoBudgetsAsync();

        await MockAuthenticatedUserAsync();

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() => Mediator.Send(new GetAllocationTemplatesQuery(ledger.Id)));
    }

    /// <summary>
    /// A ledger of the current user with "Budget" (funds Food and Rent) and "Travel" (funds Flights and Hotels); returns the ids of Food and Flights.
    /// </summary>
    private async Task<(LedgerDTO Ledger, Guid Food, Guid Flights)> SeedTwoBudgetsAsync()
    {
        var seeded = await SeedLedgerAsync("Food", "Rent");
        await Mediator.Send(new CreateBudgetCommand(seeded.Id, "Travel", [new("Flights"), new("Hotels")]));
        var ledger = await Mediator.Send(new GetLedgerQuery(seeded.Id));
        return (ledger, FundId(ledger, "Food"), FundId(ledger, "Flights"));
    }
}
