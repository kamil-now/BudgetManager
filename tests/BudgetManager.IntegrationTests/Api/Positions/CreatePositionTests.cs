using System.Net;
using System.Net.Http.Json;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Api.Positions;

public class CreatePositionTests(ITestOutputHelper testOutputHelper, ApiFixture fixture) : PositionTest(testOutputHelper, fixture)
{
    [Fact]
    public async Task CreatePosition_WhenValid_ShouldReturnCreated_And_BindTheValues()
    {
        // Arrange
        await RegisterAndLogin();
        var budget = await CreateBudgetAsync();

        // Act
        var response = await Client.PostAsJsonAsync("/api/positions", NewPosition(budget));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        var id = await response.Content.ReadFromJsonAsync<Guid>();
        var position = (await GetBudgetAsync(budget.Id)).Positions.ShouldHaveSingleItem();
        position.Id.ShouldBe(id);
        position.EarlierPayouts.ShouldBe([new(5)]);
    }
}
