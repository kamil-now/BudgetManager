using System.Net;
using System.Net.Http.Json;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Api.Budgets;

public class GetBudgetsTests(ITestOutputHelper testOutputHelper, ApiFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private const string _baseUrl = "/api/budgets";

    private sealed record BudgetItem(Guid Id, string Name, Dictionary<string, decimal> Balance);

    [Fact]
    public async Task GetBudgets_WhenUserHasBudgets_200()
    {
        // Arrange
        await RegisterAndLogin();
        var otherResponse = await Client.PostAsJsonAsync(_baseUrl, BudgetsControllerTests.ValidCommand);
        otherResponse.StatusCode.ShouldBe(HttpStatusCode.Created, await otherResponse.Content.ReadAsStringAsync());
        await RegisterAndLogin();
        var createResponse = await Client.PostAsJsonAsync(_baseUrl, BudgetsControllerTests.ValidCommand);
        createResponse.StatusCode.ShouldBe(HttpStatusCode.Created, await createResponse.Content.ReadAsStringAsync());
        var budgetId = await createResponse.Content.ReadFromJsonAsync<Guid>();

        // Act
        var response = await Client.GetAsync(_baseUrl);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var budgets = await response.Content.ReadFromJsonAsync<BudgetItem[]>();
        budgets.ShouldNotBeNull();
        budgets.ShouldHaveSingleItem().ShouldSatisfyAllConditions(
            x => x.Id.ShouldBe(budgetId),
            x => x.Balance.ShouldHaveSingleItem().ShouldBe(new KeyValuePair<string, decimal>("EUR", 123)));
    }
}
