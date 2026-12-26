using System.Net;
using System.Net.Http.Json;
using BudgetManager.Application.Models;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Api.Ledgers;

public class GetLedgerDefaultsTests(ITestOutputHelper testOutputHelper, ApiFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    [Fact]
    public async Task GetLedgerDefaults_WhenPathIsDefaults_ShouldReturnDefaults()
    {
        // Arrange
        await RegisterAndLogin();

        // Act
        var response = await Client.GetAsync("/api/ledgers/defaults");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var defaults = await response.Content.ReadFromJsonAsync<LedgerDefaultsDTO>();
        defaults!.Name.ShouldNotBeNullOrWhiteSpace();
    }
}
