using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BudgetManager.Application.Commands;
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
    public async Task GetBudgetStatistics_WhenBudgetHasInitialBalances_ShouldReturn200WithBalances()
    {
        // Arrange
        await RegisterAndLogin();
        var budgetId = await CreateBudgetAsync();

        // Act
        var response = await Client.GetAsync(Url(budgetId));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        json.RootElement.GetProperty("net").GetProperty("EUR").GetDecimal().ShouldBe(123);
        json.RootElement.GetProperty("allocated").GetProperty("EUR").GetDecimal().ShouldBe(123);
        json.RootElement.GetProperty("spent").EnumerateObject().ShouldBeEmpty();
    }

    [Fact]
    public async Task GetBudgetStatistics_WhenTypesAndAccountAreGiven_ShouldReturn200WithOnlyMatchingRows()
    {
        // Arrange
        await RegisterAndLogin();
        var created = await Client.PostAsJsonAsync("/api/budgets", new CreateBudgetCommand(
            "Budget",
            [new("Food")],
            [new(new(123, "EUR"), "Cash"), new(new(-5, "EUR"), "Debt")],
            [new("Food", new(118, "EUR"))]));
        created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        var budgetId = await created.Content.ReadFromJsonAsync<Guid>();
        var budget = await Client.GetFromJsonAsync<JsonElement>($"/api/budgets/{budgetId}");
        var debtId = budget.GetProperty("accounts").EnumerateArray().Single(x => x.GetProperty("name").GetString() == "Debt").GetProperty("id").GetGuid();

        // Act
        var response = await Client.GetAsync(Url(budgetId, $"?types=Income&accountId={debtId}"));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        json.RootElement.GetProperty("net").EnumerateObject().ShouldBeEmpty();
    }

    private async Task<Guid> CreateBudgetAsync()
    {
        var response = await Client.PostAsJsonAsync("/api/budgets", BudgetsControllerTests.ValidCommand);
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<Guid>();
    }
}
