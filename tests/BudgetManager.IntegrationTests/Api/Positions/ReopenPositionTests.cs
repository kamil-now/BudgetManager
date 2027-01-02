using System.Net;
using System.Net.Http.Json;
using BudgetManager.Application.Commands;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Api.Positions;

public class ReopenPositionTests(ITestOutputHelper testOutputHelper, ApiFixture fixture) : PositionTest(testOutputHelper, fixture)
{
    [Fact]
    public async Task ReopenPosition_WhenClosed_ShouldReturnNoContent()
    {
        // Arrange
        await RegisterAndLogin();
        var (budget, id) = await CreatePositionAsync();
        await Client.PostAsJsonAsync($"/api/positions/{id}/close", new ClosePositionCommand(id, Date, 120));

        // Act
        var response = await Client.PostAsync($"/api/positions/{id}/reopen", null);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        (await GetBudgetAsync(budget.Id)).Positions.ShouldHaveSingleItem().IsClosed.ShouldBeFalse();
    }
}
