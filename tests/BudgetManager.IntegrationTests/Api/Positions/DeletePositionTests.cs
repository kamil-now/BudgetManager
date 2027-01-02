using System.Net;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Api.Positions;

public class DeletePositionTests(ITestOutputHelper testOutputHelper, ApiFixture fixture) : PositionTest(testOutputHelper, fixture)
{
    [Fact]
    public async Task DeletePosition_WhenValid_ShouldReturnNoContent()
    {
        // Arrange
        await RegisterAndLogin();
        var (budget, id) = await CreatePositionAsync();

        // Act
        var response = await Client.DeleteAsync($"/api/positions/{id}");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        (await GetBudgetAsync(budget.Id)).Positions.ShouldBeEmpty();
    }
}
