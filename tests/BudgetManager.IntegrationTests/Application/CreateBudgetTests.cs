using BudgetManager.Application.Commands;
using BudgetManager.Application.Models;
using BudgetManager.Application.Queries;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class CreateBudgetTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private static readonly CreateFundDTO[] _funds = [new("Test Fund")];

    [Fact]
    public async Task CreateBudget_WhenLedgerBelongsToAnotherUser_ShouldThrowAuthorizationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();

        await MockAuthenticatedUserAsync();
        var command = new CreateBudgetCommand(ledger.Id, "Test Budget", _funds);

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() => Mediator.Send(command));
    }

    [Fact]
    public async Task CreateBudget_WhenNameIsEmpty_ShouldThrowValidationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();

        var command = new CreateBudgetCommand(ledger.Id, string.Empty, _funds);

        // Act & Assert
        var ex = await Should.ThrowAsync<ValidationException>(() => Mediator.Send(command));
        ex.Message.ShouldBe("Budget name cannot be empty.");
    }

    [Fact]
    public async Task CreateBudget_WhenNameIsTooLong_ShouldThrowValidationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();

        var command = new CreateBudgetCommand(ledger.Id, new string('a', Constants.MaxNameLength + 1), _funds);

        // Act & Assert
        var ex = await Should.ThrowAsync<ValidationException>(() => Mediator.Send(command));
        ex.Message.ShouldBe($"Budget name value is too long. Max length is {Constants.MaxNameLength}.");
    }

    [Fact]
    public async Task CreateBudget_WhenFundsAreEmpty_ShouldThrowValidationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();

        var command = new CreateBudgetCommand(ledger.Id, "Test Budget", []);

        // Act & Assert
        var ex = await Should.ThrowAsync<ValidationException>(() => Mediator.Send(command));
        ex.Message.ShouldBe("Funds cannot be empty.");
    }

    [Fact]
    public async Task CreateBudget_WhenBudgetWithSameNameExistsInLedger_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();
        var command = new CreateBudgetCommand(ledger.Id, "Test Budget", _funds);
        await Mediator.Send(command);

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(command));
        ex.Message.ShouldBe($"Budget with name {command.Name} already exists in the ledger.");
    }

    [Fact]
    public async Task CreateBudget_WhenBudgetWithSameNameExistsInAnotherLedger_ShouldCreateNewEntity()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();
        var otherLedger = await SeedLedgerAsync();
        await Mediator.Send(new CreateBudgetCommand(otherLedger.Id, "Test Budget", _funds));

        // Act
        var budgetId = await Mediator.Send(new CreateBudgetCommand(ledger.Id, "Test Budget", _funds));

        // Assert
        budgetId.ShouldNotBe(Guid.Empty);
    }

    [Fact]
    public async Task CreateBudget_WhenLedgerHasBudgets_ShouldListItLast()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();

        // Act
        await Mediator.Send(new CreateBudgetCommand(ledger.Id, "A Budget", _funds));

        // Assert
        (await Mediator.Send(new GetLedgerQuery(ledger.Id))).Budgets.Select(x => x.Name).ShouldBe(["Budget", "A Budget"]);
    }

    [Fact]
    public async Task CreateBudget_WhenCalled_ShouldCreateItWithItsFunds()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();
        var command = new CreateBudgetCommand(ledger.Id, "Test Budget", _funds);

        // Act
        var budgetId = await Mediator.Send(command);

        // Assert
        var budget = await DbContext.Budgets.AsNoTracking().Include(x => x.Funds).SingleAsync(x => x.Id == budgetId);
        budget.ShouldSatisfyAllConditions(
            x => x.Name.ShouldBe(command.Name),
            x => x.LedgerId.ShouldBe(ledger.Id),
            x => x.Funds.ShouldHaveSingleItem().Name.ShouldBe(_funds[0].Name));
    }
}
