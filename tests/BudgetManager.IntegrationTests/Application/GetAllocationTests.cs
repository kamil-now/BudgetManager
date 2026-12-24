using BudgetManager.Application.Commands;
using BudgetManager.Application.Models;
using BudgetManager.Application.Queries;
using BudgetManager.Application.Validators;
using BudgetManager.Domain.Enums;
using BudgetManager.Domain.Models;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class GetAllocationTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private static readonly DateTimeOffset Date = new(2026, 4, 2, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task GetAllocation_WhenAllocationBelongsToUser_ShouldReturnItWithItsStepsInOrder()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent");
        var food = new AllocationStepDTO(FundId(ledger, "Food"), 1, AllocationStepType.Remainder);
        var rent = new AllocationStepDTO(FundId(ledger, "Rent"), 0, AllocationStepType.Fixed, 60);
        var id = await Mediator.Send(new CreateAllocationCommand(ledger.Id, 100, "EUR", [food, rent], Date, "Bonus"));

        // Act
        var result = await Mediator.Send(new GetAllocationQuery(ledger.Id, id));

        // Assert
        result.ShouldSatisfyAllConditions(
            x => x.Id.ShouldBe(id),
            x => x.Currency.ShouldBe("EUR"),
            x => x.Amount.ShouldBe(100),
            x => x.Date.ShouldBe(Date),
            x => x.Title.ShouldBe("Bonus"),
            x => x.IsInitial.ShouldBeFalse(),
            x => x.Steps.ShouldBe([rent, food]));
    }

    [Fact]
    public async Task GetAllocation_WhenAllocationBelongsToAnotherUser_ShouldThrowAuthorizationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        var id = await SeedAllocationAsync(ledger.Id, "EUR", Date, new FundAmount(FundId(ledger, "Food"), 20));

        await MockAuthenticatedUserAsync();

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() => Mediator.Send(new GetAllocationQuery(ledger.Id, id)));
    }
}
