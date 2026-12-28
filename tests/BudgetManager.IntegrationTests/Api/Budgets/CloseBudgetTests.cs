using System.Net;
using System.Net.Http.Json;
using BudgetManager.Application.Commands;
using BudgetManager.Application.Models;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Api.Budgets;

public class CloseBudgetTests(ITestOutputHelper testOutputHelper, ApiFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    [Fact]
    public async Task CloseBudget_WhenBudgetBelongsToUser_ShouldReturnCreatedWithSuccessorId()
    {
        // Arrange
        await RegisterAndLogin();
        var budgetId = await CreateBudgetAsync();

        // Act
        var response = await Client.PostAsJsonAsync($"/api/budgets/{budgetId}/close", new CloseBudgetCommand(budgetId, "Next", [new("Food")]));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        (await response.Content.ReadFromJsonAsync<Guid>()).ShouldNotBe(budgetId);
    }

    [Fact]
    public async Task CloseBudget_WhenIdsDiffer_ShouldReturnBadRequest()
    {
        // Arrange
        await RegisterAndLogin();
        var budgetId = await CreateBudgetAsync();

        // Act
        var response = await Client.PostAsJsonAsync($"/api/budgets/{Guid.NewGuid()}/close", new CloseBudgetCommand(budgetId, "Next", [new("Food")]));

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
