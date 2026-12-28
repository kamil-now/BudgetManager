using System.Net;
using System.Net.Http.Json;
using BudgetManager.Application.Commands;
using BudgetManager.Application.Models;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Api.Budgets;

public class CreateAllocationTests(ITestOutputHelper testOutputHelper, ApiFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private sealed record BudgetShape(Guid Id, FundShape[] Funds);
    private sealed record FundShape(Guid Id, string Name);

    private static string Url(Guid budgetId) => $"/api/budgets/{budgetId}/allocations";

    private static object Body(Guid budgetId, Guid fundId) => new
    {
        budgetId,
        currency = "EUR",
        amount = 25m,
        steps = new[] { new { fundId, sequence = 0, type = 2 } }
    };

    [Fact]
    public async Task CreateAllocation_WhenRequestIsValid_201_WithAllocationId()
    {
        // Arrange
        await RegisterAndLogin();
        var budget = await CreateBudgetAsync();

        // Act
        var response = await Client.PostAsJsonAsync(Url(budget.Id), Body(budget.Id, Food(budget)));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        (await response.Content.ReadFromJsonAsync<Guid>()).ShouldNotBe(Guid.Empty);
    }

    private static Guid Food(BudgetShape budget) => budget.Funds.Single(x => x.Name == "Food").Id;

    private async Task<BudgetShape> CreateBudgetAsync()
    {
        var createResponse = await Client.PostAsJsonAsync("/api/budgets", new CreateBudgetCommand(
            "[budget name]",
            [new CreateFundDTO("Food")],
            [new(new(0, "EUR"), "[account name]")]));
        createResponse.StatusCode.ShouldBe(HttpStatusCode.Created, await createResponse.Content.ReadAsStringAsync());
        var budgetId = await createResponse.Content.ReadFromJsonAsync<Guid>();
        return (await Client.GetFromJsonAsync<BudgetShape>($"/api/budgets/{budgetId}"))!;
    }
}
