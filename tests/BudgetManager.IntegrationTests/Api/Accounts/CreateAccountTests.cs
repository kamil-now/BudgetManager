using System.Net;
using System.Net.Http.Json;
using BudgetManager.Application.Commands;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Api.Accounts;

public class CreateAccountTests(ITestOutputHelper testOutputHelper, ApiFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private readonly string _url = "/api/accounts";

    [Fact]
    public async Task CreateAccount_WhenSessionIsValid_Succeeds()
    {
        // Arrange
        await RegisterAndLogin();

        // Act
        var response = await Client.PostAsJsonAsync(_url, new { });

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CreateAccount_WhenValidRequest_ReturnsCreated()
    {
        // Arrange
        await RegisterAndLogin();

        var budgetResponse = await Client.PostAsJsonAsync("/api/budgets", Budgets.BudgetsControllerTests.ValidCommand);
        budgetResponse.StatusCode.ShouldBe(HttpStatusCode.Created);
        var budgetId = await budgetResponse.Content.ReadFromJsonAsync<Guid>();

        var request = new CreateAccountCommand(
          budgetId,
          new(100, "PLN"),
          "Test Account");

        // Act
        var response = await Client.PostAsJsonAsync(_url, request);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var responseContent = await response.Content.ReadFromJsonAsync<Guid>();
        responseContent.ShouldNotBe(Guid.Empty);
    }
}
