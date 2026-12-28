using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Api.Budgets;

public class GetBudgetStatisticsTests(ITestOutputHelper testOutputHelper, ApiFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private static string Url(Guid budgetId, string query = "") => $"/api/budgets/{budgetId}/statistics{query}";

    [Fact]
    public async Task GetBudgetStatistics_WhenFromIsAfterTo_422()
    {
        // Arrange
        await RegisterAndLogin();
        var budgetId = await CreateBudgetAsync();

        // Act
        var response = await Client.GetAsync(Url(budgetId, "?from=2025-03-01T00:00:00Z&to=2025-01-01T00:00:00Z"));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task GetBudgetStatistics_WhenBudgetHasFunds_200_WithFundFlowsAndNoTags()
    {
        // Arrange
        await RegisterAndLogin();
        var budgetId = await CreateBudgetAsync();

        // Act
        var response = await Client.GetAsync(Url(budgetId));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var fund = json.RootElement.GetProperty("funds")[0];
        fund.GetProperty("flows").GetProperty("EUR").GetProperty("allocated").GetDecimal().ShouldBe(0);
        fund.GetProperty("flows").GetProperty("EUR").GetProperty("ending").GetDecimal().ShouldBe(123);
        json.RootElement.GetProperty("fundTotals").GetProperty("EUR").GetProperty("ending").GetDecimal().ShouldBe(123);
        json.RootElement.TryGetProperty("tags", out _).ShouldBeFalse();
    }

    private async Task<Guid> CreateBudgetAsync()
    {
        var response = await Client.PostAsJsonAsync("/api/budgets", BudgetsControllerTests.ValidCommand);
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<Guid>();
    }
}
