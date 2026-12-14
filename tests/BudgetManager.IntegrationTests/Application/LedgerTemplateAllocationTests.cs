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
/// Allocating an income by a ledger's allocation template, whose steps name funds of any of the ledger's budgets.
/// </summary>
public class LedgerTemplateAllocationTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    [Fact]
    public async Task CreateAccountTransaction_WhenTemplateSplitsBetweenFundsOfSeveralBudgets_ShouldAllocateToThoseFunds()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var seed = await SeedAsync();

        // Act
        var id = await Mediator.Send(new CreateAccountTransactionCommand(
            seed.AccountId, new(1000, "EUR"), DateTimeOffset.UtcNow, "Salary",
            Allocation: new AllocationInput(TemplateId: seed.Template)));

        // Assert
        // Rent 400, half of the remaining 600 to Food, the rest to Flights
        (await AllocationsOfAsync(id)).Select(x => (x.FundId, x.Value.Amount)).ShouldBe([
            (seed.Rent, 400m),
            (seed.Food, 300m),
            (seed.Flights, 300m)], ignoreOrder: true);
    }

    [Fact]
    public async Task CreateAccountTransaction_WhenTemplateFundIsArchived_ShouldThrowValidationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var seed = await SeedAsync();
        await Mediator.Send(new UpdateBudgetCommand(seed.Travel, "Travel", [new(seed.Flights, "Flights", true), new(seed.Hotels, "Hotels")]));

        // Act & Assert
        var ex = await Should.ThrowAsync<ValidationException>(() => Mediator.Send(new CreateAccountTransactionCommand(
            seed.AccountId, new(1000, "EUR"), DateTimeOffset.UtcNow, "Salary",
            Allocation: new AllocationInput(TemplateId: seed.Template))));
        ex.Message.ShouldBe("An archived fund cannot get new money.");
    }

    [Fact]
    public async Task UpdateAccountTransaction_WhenAllocationUsesTemplate_ShouldReplaceTheAllocations()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var seed = await SeedAsync();
        var date = DateTimeOffset.UtcNow;
        var id = await Mediator.Send(new CreateAccountTransactionCommand(
            seed.AccountId, new(100, "EUR"), date, "Salary",
            Allocation: new AllocationInput(Lines: [new(seed.Food, 0, AllocationType.Fixed, 100), new(seed.Food, 1, AllocationType.Remainder)])));

        // Act
        await Mediator.Send(new UpdateAccountTransactionCommand(id, seed.AccountId, new(1000, "EUR"), date, "Salary",
            Allocation: new AllocationInput(TemplateId: seed.Template)));

        // Assert
        (await AllocationsOfAsync(id)).Sum(x => x.Value.Amount).ShouldBe(1000);
    }

    private sealed record Seed(
        Guid AccountId,
        Guid Travel,
        Guid Food,
        Guid Rent,
        Guid Flights,
        Guid Hotels,
        Guid Template);

    /// <summary>
    /// A ledger with "Budget" (Food, Rent) and "Travel" (Flights, Hotels), and the template "Salary": Rent 400, then
    /// 50% of the rest to Food, then the rest to Flights.
    /// </summary>
    private async Task<Seed> SeedAsync()
    {
        var seeded = await SeedLedgerAsync("Food", "Rent");
        var travel = await Mediator.Send(new CreateBudgetCommand(seeded.Id, "Travel", [new("Flights"), new("Hotels")]));
        var ledger = await Mediator.Send(new GetLedgerQuery(seeded.Id));

        var template = await CreateTemplateAsync(ledger.Id, "Salary",
            new AllocationLine(FundId(ledger, "Rent"), 0, AllocationType.Fixed, Amount: 400),
            new AllocationLine(FundId(ledger, "Food"), 1, AllocationType.Percent, Percent: 50),
            new AllocationLine(FundId(ledger, "Flights"), 2, AllocationType.Remainder));

        return new Seed(
            ledger.Accounts.Single().Id,
            travel,
            FundId(ledger, "Food"),
            FundId(ledger, "Rent"),
            FundId(ledger, "Flights"),
            FundId(ledger, "Hotels"),
            template);
    }

    private async Task<FundTransaction[]> AllocationsOfAsync(Guid accountTransactionId)
        => [.. await EntityStore.GetAsync<FundTransaction>(x => x.AccountTransactionId == accountTransactionId, default)];
}
