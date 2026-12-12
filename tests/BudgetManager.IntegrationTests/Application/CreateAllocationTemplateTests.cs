using BudgetManager.Application.Commands;
using BudgetManager.Application.Queries;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Enums;
using BudgetManager.Domain.Models;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class CreateAllocationTemplateTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    [Fact]
    public async Task CreateAllocationTemplate_WhenValid_ShouldCreateNamedTemplate()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent");
        var budgetId = ledger.Budgets.Single().Id;

        // Act
        var id = await CreateTemplateAsync(budgetId, "Salary",
            new AllocationLine(FundId(ledger, "Rent"), 0, AllocationType.Fixed, Amount: 800),
            new AllocationLine(FundId(ledger, "Food"), 1, AllocationType.Remainder));

        // Assert
        var template = (await Mediator.Send(new GetAllocationTemplatesQuery(budgetId))).ShouldHaveSingleItem();
        template.Id.ShouldBe(id);
        template.Name.ShouldBe("Salary");
        template.MinimumAmount.ShouldBe(800);
        template.Lines.Select(x => x.Type).ShouldBe([AllocationType.Fixed, AllocationType.Remainder]);
    }

    [Fact]
    public async Task CreateAllocationTemplate_WhenNameIsTaken_ShouldThrowConflictException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        var budgetId = ledger.Budgets.Single().Id;
        var line = new AllocationLine(FundId(ledger, "Food"), 0, AllocationType.Remainder);
        await CreateTemplateAsync(budgetId, "Salary", line);

        // Act & Assert
        await Should.ThrowAsync<ConflictException>(() => CreateTemplateAsync(budgetId, "Salary", line));
    }

    [Theory]
    [InlineData("")]
    public async Task CreateAllocationTemplate_WhenNameIsEmpty_ShouldThrowValidationException(string name)
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");

        // Act & Assert
        await Should.ThrowAsync<ValidationException>(() => CreateTemplateAsync(
            ledger.Budgets.Single().Id, name, new AllocationLine(FundId(ledger, "Food"), 0, AllocationType.Remainder)));
    }

    [Fact]
    public async Task CreateAllocationTemplate_WhenNameIsTooLong_ShouldThrowValidationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");

        // Act & Assert
        await Should.ThrowAsync<ValidationException>(() => CreateTemplateAsync(
            ledger.Budgets.Single().Id, new string('a', Constants.MaxNameLength + 1), new AllocationLine(FundId(ledger, "Food"), 0, AllocationType.Remainder)));
    }

    [Fact]
    public async Task CreateAllocationTemplate_WhenThereAreNoLines_ShouldThrowValidationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");

        // Act & Assert
        await Should.ThrowAsync<ValidationException>(() => CreateTemplateAsync(ledger.Budgets.Single().Id, "Salary"));
    }

    [Fact]
    public async Task CreateAllocationTemplate_WhenLastStepDoesNotTakeTheRest_ShouldThrowValidationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent");

        // Act & Assert
        var ex = await Should.ThrowAsync<ValidationException>(() => CreateTemplateAsync(
            ledger.Budgets.Single().Id,
            "Salary",
            new AllocationLine(FundId(ledger, "Food"), 0, AllocationType.Remainder),
            new AllocationLine(FundId(ledger, "Rent"), 1, AllocationType.Fixed, Amount: 10)));
        ex.Message.ShouldBe("The last step, and only the last step, is the remainder.");
    }

    [Fact]
    public async Task CreateAllocationTemplate_WhenLineAllocatesToFundOfAnotherBudget_ShouldThrowValidationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        var otherBudgetId = await Mediator.Send(new CreateBudgetCommand(ledger.Id, "Other", [new("Travel")]));
        var otherLedger = await Mediator.Send(new GetLedgerQuery(ledger.Id));
        var travelId = FundId(otherLedger, "Travel");

        // Act & Assert
        await Should.ThrowAsync<ValidationException>(() => CreateTemplateAsync(
            ledger.Budgets.Single(x => x.Id != otherBudgetId).Id, "Salary", new AllocationLine(travelId, 0, AllocationType.Remainder)));
    }

    [Fact]
    public async Task CreateAllocationTemplate_WhenBudgetBelongsToAnotherUser_ShouldThrowAuthorizationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");

        await MockAuthenticatedUserAsync();

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() => CreateTemplateAsync(
            ledger.Budgets.Single().Id, "Salary", new AllocationLine(FundId(ledger, "Food"), 0, AllocationType.Remainder)));
    }
}
