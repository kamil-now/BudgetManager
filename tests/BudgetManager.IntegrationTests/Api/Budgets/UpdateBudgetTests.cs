using System.Net;
using System.Net.Http.Json;
using BudgetManager.Application.Commands;
using BudgetManager.Application.Models;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Api.Budgets;

public class UpdateBudgetTests(ITestOutputHelper testOutputHelper, ApiFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private sealed record BudgetShape(string Name);

    [Fact]
    public async Task UpdateBudget_WhenNameChanges_ShouldReturnNoContent_And_BindName()
    {
        // Arrange
        await RegisterAndLogin();
        var budgetId = await CreateBudgetAsync();

        // Act
        var response = await Client.PutAsJsonAsync($"/api/budgets/{budgetId}", new UpdateBudgetCommand(budgetId, "Household"));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        (await Client.GetFromJsonAsync<BudgetShape>($"/api/budgets/{budgetId}"))!.Name.ShouldBe("Household");
    }

    [Fact]
    public async Task UpdateBudget_WhenIdsDiffer_ShouldReturnBadRequest()
    {
        // Arrange
        await RegisterAndLogin();
        var budgetId = await CreateBudgetAsync();

        // Act
        var response = await Client.PutAsJsonAsync($"/api/budgets/{Guid.NewGuid()}", new UpdateBudgetCommand(budgetId, "Household"));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, await response.Content.ReadAsStringAsync());
    }

    private async Task<Guid> CreateBudgetAsync()
    {
        var response = await Client.PostAsJsonAsync("/api/budgets", new CreateBudgetCommand(
            "[budget name]",
            [new CreateFundDTO("Food")],
            [new(new(0, "EUR"), "[account name]")]));
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<Guid>();
    }
}
