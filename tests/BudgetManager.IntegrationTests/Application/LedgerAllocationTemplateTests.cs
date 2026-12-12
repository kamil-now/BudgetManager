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

/// <summary>
/// Create, update, delete and get of a ledger's allocation templates.
/// </summary>
public class LedgerAllocationTemplateTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    [Fact]
    public async Task CreateLedgerAllocationTemplate_WhenLinesUseFundsOfSeveralBudgets_ShouldCreateTemplate()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (ledger, food, flights) = await SeedTwoBudgetsAsync();

        // Act
        var id = await Mediator.Send(new CreateLedgerAllocationTemplateCommand(ledger.Id, "Salary", [
            new(food, 0, AllocationType.Fixed, Amount: 500),
            new(flights, 1, AllocationType.Remainder)]));

        // Assert
        var template = (await Mediator.Send(new GetLedgerAllocationTemplatesQuery(ledger.Id))).ShouldHaveSingleItem();
        template.Id.ShouldBe(id);
        template.Name.ShouldBe("Salary");
        template.MinimumAmount.ShouldBe(500);
    }

    [Fact]
    public async Task GetLedgerAllocationTemplates_ShouldReturnTheFundOfEveryLine()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (ledger, food, flights) = await SeedTwoBudgetsAsync();
        await CreateLedgerTemplateAsync(ledger.Id, "Salary",
            new AllocationLine(food, 0, AllocationType.Fixed, Amount: 500),
            new AllocationLine(flights, 1, AllocationType.Remainder));

        // Act
        var template = (await Mediator.Send(new GetLedgerAllocationTemplatesQuery(ledger.Id))).ShouldHaveSingleItem();

        // Assert
        template.Lines.Select(x => (x.FundId, x.FundName, x.Sequence, x.Type, x.Amount, x.Percent)).ShouldBe([
            (food, "Food", 0, AllocationType.Fixed, (decimal?)500, (decimal?)null),
            (flights, "Flights", 1, AllocationType.Remainder, null, null)]);
    }

    [Fact]
    public async Task CreateLedgerAllocationTemplate_WhenNameIsTaken_ShouldThrowConflictException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (ledger, food, _) = await SeedTwoBudgetsAsync();
        await CreateLedgerTemplateAsync(ledger.Id, "Salary", new AllocationLine(food, 0, AllocationType.Remainder));

        // Act & Assert
        await Should.ThrowAsync<ConflictException>(() =>
            CreateLedgerTemplateAsync(ledger.Id, "Salary", new AllocationLine(food, 0, AllocationType.Remainder)));
    }

    [Fact]
    public async Task CreateLedgerAllocationTemplate_WhenFundIsOfAnotherLedger_ShouldThrowValidationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (ledger, _, _) = await SeedTwoBudgetsAsync();
        var otherLedger = await SeedLedgerAsync();

        // Act & Assert
        var ex = await Should.ThrowAsync<ValidationException>(() => CreateLedgerTemplateAsync(
            ledger.Id, "Salary", new AllocationLine(FundId(otherLedger, "Food"), 0, AllocationType.Remainder)));
        ex.Message.ShouldBe("Allocated funds must belong to a budget in the ledger.");
    }

    [Fact]
    public async Task UpdateLedgerAllocationTemplate_WhenFundIsOfAnotherLedger_ShouldThrowValidationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (ledger, food, _) = await SeedTwoBudgetsAsync();
        var otherLedger = await SeedLedgerAsync();
        var id = await CreateLedgerTemplateAsync(ledger.Id, "Salary", new AllocationLine(food, 0, AllocationType.Remainder));

        // Act & Assert
        var ex = await Should.ThrowAsync<ValidationException>(() => Mediator.Send(new UpdateLedgerAllocationTemplateCommand(
            ledger.Id, id, "Salary", [new(FundId(otherLedger, "Food"), 0, AllocationType.Remainder)])));
        ex.Message.ShouldBe("Allocated funds must belong to a budget in the ledger.");
    }

    [Fact]
    public async Task CreateLedgerAllocationTemplate_WhenLinesAreInvalid_ShouldThrowValidationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (ledger, _, _) = await SeedTwoBudgetsAsync();

        // Act & Assert
        await Should.ThrowAsync<ValidationException>(() => CreateLedgerTemplateAsync(ledger.Id, "Salary"));
    }

    [Fact]
    public async Task CreateLedgerAllocationTemplate_WhenLedgerBelongsToAnotherUser_ShouldThrowAuthorizationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (ledger, food, _) = await SeedTwoBudgetsAsync();

        await MockAuthenticatedUserAsync();

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() =>
            CreateLedgerTemplateAsync(ledger.Id, "Salary", new AllocationLine(food, 0, AllocationType.Remainder)));
    }

    [Fact]
    public async Task UpdateLedgerAllocationTemplate_WhenValid_ShouldRenameItAndReplaceItsLines()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (ledger, food, flights) = await SeedTwoBudgetsAsync();
        var id = await CreateLedgerTemplateAsync(ledger.Id, "Salary", new AllocationLine(food, 0, AllocationType.Remainder));

        // Act
        await Mediator.Send(new UpdateLedgerAllocationTemplateCommand(ledger.Id, id, "Bonus", [
            new(flights, 0, AllocationType.Remainder)]));

        // Assert
        var template = (await Mediator.Send(new GetLedgerAllocationTemplatesQuery(ledger.Id))).ShouldHaveSingleItem();
        template.Name.ShouldBe("Bonus");
        template.Lines.ShouldHaveSingleItem().FundId.ShouldBe(flights);
    }

    [Fact]
    public async Task UpdateLedgerAllocationTemplate_WhenTemplateBelongsToAnotherLedger_ShouldThrowNotFoundException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (ledger, food, _) = await SeedTwoBudgetsAsync();
        var otherLedger = await SeedLedgerAsync();
        var id = await CreateLedgerTemplateAsync(ledger.Id, "Salary", new AllocationLine(food, 0, AllocationType.Remainder));

        // Act & Assert
        await Should.ThrowAsync<NotFoundException>(() => Mediator.Send(new UpdateLedgerAllocationTemplateCommand(
            otherLedger.Id, id, "Salary", [new(FundId(otherLedger, "Food"), 0, AllocationType.Remainder)])));
    }

    [Fact]
    public async Task DeleteLedgerAllocationTemplate_WhenItExists_ShouldDeleteIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (ledger, food, _) = await SeedTwoBudgetsAsync();
        var id = await CreateLedgerTemplateAsync(ledger.Id, "Salary", new AllocationLine(food, 0, AllocationType.Remainder));

        // Act
        await Mediator.Send(new DeleteLedgerAllocationTemplateCommand(ledger.Id, id));

        // Assert
        (await Mediator.Send(new GetLedgerAllocationTemplatesQuery(ledger.Id))).ShouldBeEmpty();
    }

    [Fact]
    public async Task DeleteLedgerAllocationTemplate_WhenTemplateBelongsToAnotherLedger_ShouldThrowNotFoundException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (ledger, food, _) = await SeedTwoBudgetsAsync();
        var otherLedger = await SeedLedgerAsync();
        var id = await CreateLedgerTemplateAsync(ledger.Id, "Salary", new AllocationLine(food, 0, AllocationType.Remainder));

        // Act & Assert
        await Should.ThrowAsync<NotFoundException>(() => Mediator.Send(new DeleteLedgerAllocationTemplateCommand(otherLedger.Id, id)));
    }

    [Fact]
    public async Task GetLedgerAllocationTemplates_WhenLedgerBelongsToAnotherUser_ShouldThrowAuthorizationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (ledger, _, _) = await SeedTwoBudgetsAsync();

        await MockAuthenticatedUserAsync();

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() => Mediator.Send(new GetLedgerAllocationTemplatesQuery(ledger.Id)));
    }

    [Fact]
    public async Task DeleteBudget_WhenLedgerTemplateAllocatesToItsFund_ShouldDeleteTheLinesOfIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (ledger, food, flights) = await SeedTwoBudgetsAsync();
        var id = await CreateLedgerTemplateAsync(ledger.Id, "Salary",
            new AllocationLine(food, 0, AllocationType.Fixed, Amount: 10),
            new AllocationLine(flights, 1, AllocationType.Remainder));

        // Act
        await EntityStore.DeleteAsync<Budget>(ledger.Budgets.Single(x => x.Name == "Travel").Id);
        await EntityStore.SaveChangesAsync();

        // Assert
        (await EntityStore.GetAsync<LedgerAllocationTemplateLine>(x => x.LedgerAllocationTemplateId == id, default))
            .ShouldHaveSingleItem().FundId.ShouldBe(food);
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

    private Task<Guid> CreateLedgerTemplateAsync(Guid ledgerId, string name, params AllocationLine[] lines)
        => Mediator.Send(new CreateLedgerAllocationTemplateCommand(ledgerId, name, lines));
}
