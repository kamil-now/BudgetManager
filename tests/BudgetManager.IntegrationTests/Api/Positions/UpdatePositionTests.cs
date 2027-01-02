using System.Net;
using System.Net.Http.Json;
using BudgetManager.Application.Commands;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Api.Positions;

public class UpdatePositionTests(ITestOutputHelper testOutputHelper, ApiFixture fixture) : PositionTest(testOutputHelper, fixture)
{
    [Fact]
    public async Task UpdatePosition_WhenValid_ShouldReturnNoContent_And_BindTheValues()
    {
        // Arrange
        await RegisterAndLogin();
        var (budget, id) = await CreatePositionAsync();

        // Act
        var response = await Client.PutAsJsonAsync($"/api/positions/{id}", Change(budget, id));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        var position = (await GetBudgetAsync(budget.Id)).Positions.ShouldHaveSingleItem();
        (position.Name, position.LastValue, position.TaxPercent).ShouldBe(("Shares", 120, 19));
        position.EarlierPayouts.ShouldBe([new(7)]);
    }

    [Fact]
    public async Task UpdatePosition_WhenRouteIdDiffers_ShouldReturnBadRequest()
    {
        // Arrange
        await RegisterAndLogin();
        var (budget, id) = await CreatePositionAsync();

        // Act
        var response = await Client.PutAsJsonAsync($"/api/positions/{Guid.NewGuid()}", Change(budget, id));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    private static UpdatePositionCommand Change(BudgetShape budget, Guid id)
        => new(id, budget.Accounts.Single().Id, budget.Funds.Single().Id, "Shares", Date, new(100, "EUR"), 120, 19, Date, EarlierPayouts: [new(Date, 7)]);
}
