using System.Net;
using System.Net.Http.Json;
using BudgetManager.Application.Models;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Api.Budgets;

public class GetBudgetDefaultsTests(ITestOutputHelper testOutputHelper, ApiFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    [Fact]
    public async Task GetBudgetDefaults_WhenPathIsDefaults_ShouldReturnDefaults()
    {
        // Arrange
        await RegisterAndLogin();

        // Act
        var response = await Client.GetAsync("/api/budgets/defaults");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var defaults = await response.Content.ReadFromJsonAsync<BudgetDefaultsDTO>();
        defaults!.Name.ShouldNotBeNullOrWhiteSpace();
    }
}
