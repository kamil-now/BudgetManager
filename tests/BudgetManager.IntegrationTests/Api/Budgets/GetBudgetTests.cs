using System.Net;
using System.Net.Http.Json;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Api.Budgets;

public class GetBudgetTests(ITestOutputHelper testOutputHelper, ApiFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private sealed record BudgetShape(Guid Id, FundShape[] Funds);
    private sealed record FundShape(string Name);

    [Fact]
    public async Task GetBudget_WhenBudgetBelongsToUser_200()
    {
        // Arrange
        await RegisterAndLogin();
        var createResponse = await Client.PostAsJsonAsync("/api/budgets", BudgetsControllerTests.ValidCommand);
        createResponse.StatusCode.ShouldBe(HttpStatusCode.Created, await createResponse.Content.ReadAsStringAsync());
        var budgetId = await createResponse.Content.ReadFromJsonAsync<Guid>();

        // Act
        var response = await Client.GetAsync($"/api/budgets/{budgetId}");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var budget = await response.Content.ReadFromJsonAsync<BudgetShape>();
        budget.ShouldNotBeNull();
        budget.ShouldSatisfyAllConditions(
            x => x.Id.ShouldBe(budgetId),
            x => x.Funds.Select(f => f.Name).ShouldBe(["[fund name]"]));
    }
}
