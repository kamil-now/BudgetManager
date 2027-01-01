using System.Net;
using System.Net.Http.Json;
using BudgetManager.Application.Commands;
using BudgetManager.Application.Models;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Api.Positions;

public abstract class PositionTest(ITestOutputHelper testOutputHelper, ApiFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    protected static readonly DateTimeOffset Date = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    protected sealed record BudgetShape(Guid Id, Shape[] Accounts, Shape[] Funds, PositionShape[] Positions);
    protected sealed record Shape(Guid Id);
    protected sealed record PositionShape(Guid Id, string Name, bool IsClosed, decimal? LastValue, decimal? TaxPercent, PayoutShape[] EarlierPayouts);
    protected sealed record PayoutShape(decimal Amount);

    protected async Task<BudgetShape> CreateBudgetAsync()
    {
        var response = await Client.PostAsJsonAsync("/api/budgets", new CreateBudgetCommand(
            "[budget name]",
            [new CreateFundDTO("Food")],
            [new(new(100, "EUR"), "[account name]")],
            [new("Food", new(100, "EUR"))]));
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return await GetBudgetAsync(await response.Content.ReadFromJsonAsync<Guid>());
    }

    protected async Task<BudgetShape> GetBudgetAsync(Guid budgetId)
        => (await Client.GetFromJsonAsync<BudgetShape>($"/api/budgets/{budgetId}"))!;

    protected static CreatePositionCommand NewPosition(BudgetShape budget)
        => new(budget.Accounts.Single().Id, budget.Funds.Single().Id, "Bond", Date, new(100, "EUR"), [new(Date, 5)]);

    protected async Task<(BudgetShape Budget, Guid PositionId)> CreatePositionAsync()
    {
        var budget = await CreateBudgetAsync();
        var response = await Client.PostAsJsonAsync("/api/positions", NewPosition(budget));
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return (budget, await response.Content.ReadFromJsonAsync<Guid>());
    }
}
