using System.Net;
using System.Net.Http.Json;
using BudgetManager.Application.Commands;
using BudgetManager.Application.Models;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Api.Budgets;

public class DeleteAllocationTests(ITestOutputHelper testOutputHelper, ApiFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private sealed record BudgetShape(Guid Id, FundShape[] Funds);
    private sealed record FundShape(Guid Id, string Name);

    [Fact]
    public async Task DeleteAllocation_WhenAllocationBelongsToUser_204()
    {
        // Arrange
        await RegisterAndLogin();
        var budget = await CreateBudgetAsync();
        var allocationId = await AllocateAsync(budget);

        // Act
        var response = await Client.DeleteAsync($"/api/budgets/{budget.Id}/allocations/{allocationId}");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
    }

    private static Guid Food(BudgetShape budget) => budget.Funds.Single(x => x.Name == "Food").Id;

    private async Task<Guid> AllocateAsync(BudgetShape budget)
    {
        var response = await Client.PostAsJsonAsync($"/api/budgets/{budget.Id}/allocations", new
        {
            budgetId = budget.Id,
            currency = "EUR",
            amount = 25m,
            steps = new[] { new { fundId = Food(budget), sequence = 0, type = 2 } }
        });
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<Guid>();
    }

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
