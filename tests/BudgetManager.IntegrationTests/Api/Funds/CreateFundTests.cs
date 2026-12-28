using System.Net;
using System.Net.Http.Json;
using BudgetManager.Application.Commands;
using BudgetManager.Application.Models;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Api.Funds;

public class CreateFundTests(ITestOutputHelper testOutputHelper, ApiFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private sealed record BudgetShape(Guid Id, FundShape[] Funds);
    private sealed record FundShape(Guid Id, string Name);

    [Fact]
    public async Task CreateFund_WhenValid_ShouldReturnCreated()
    {
        // Arrange
        await RegisterAndLogin();
        var budget = await CreateBudgetAsync();

        // Act
        var response = await Client.PostAsJsonAsync("/api/funds", new CreateFundCommand(budget.Id, "Repairs"));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        var id = await response.Content.ReadFromJsonAsync<Guid>();
        var created = await Client.GetFromJsonAsync<BudgetShape>($"/api/budgets/{budget.Id}");
        created.ShouldNotBeNull().Funds.ShouldContain(x => x.Id == id && x.Name == "Repairs");
    }

    private async Task<BudgetShape> CreateBudgetAsync()
    {
        var createResponse = await Client.PostAsJsonAsync("/api/budgets", new CreateBudgetCommand(
            "[budget name]",
            [new CreateFundDTO("Food"), new CreateFundDTO("Rent")],
            [new(new(0, "EUR"), "[account name]")]));
        createResponse.StatusCode.ShouldBe(HttpStatusCode.Created, await createResponse.Content.ReadAsStringAsync());
        var budgetId = await createResponse.Content.ReadFromJsonAsync<Guid>();
        return (await Client.GetFromJsonAsync<BudgetShape>($"/api/budgets/{budgetId}"))!;
    }
}
