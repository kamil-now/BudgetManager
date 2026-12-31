using System.Net;
using System.Net.Http.Json;
using BudgetManager.Application.Commands;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Api.Positions;

public class ClosePositionTests(ITestOutputHelper testOutputHelper, ApiFixture fixture) : PositionTest(testOutputHelper, fixture)
{
    [Fact]
    public async Task ClosePosition_WhenValid_ShouldReturnNoContent_And_BindTheValue()
    {
        // Arrange
        await RegisterAndLogin();
        var (budget, id) = await CreatePositionAsync();

        // Act
        var response = await Client.PostAsJsonAsync($"/api/positions/{id}/close", new ClosePositionCommand(id, Date, 120));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        var position = (await GetBudgetAsync(budget.Id)).Positions.ShouldHaveSingleItem();
        (position.IsClosed, position.LastValue).ShouldBe((true, 120));
    }

    [Fact]
    public async Task ClosePosition_WhenRouteIdDiffers_ShouldReturnBadRequest()
    {
        // Arrange
        await RegisterAndLogin();
        var (_, id) = await CreatePositionAsync();

        // Act
        var response = await Client.PostAsJsonAsync($"/api/positions/{Guid.NewGuid()}/close", new ClosePositionCommand(id, Date, 120));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }
}
