using System.Net;
using System.Net.Http.Json;
using BudgetManager.Application.Commands;
using BudgetManager.Application.Models;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Api.Funds;

public class UpdateFundTests(ITestOutputHelper testOutputHelper, ApiFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private sealed record BudgetShape(Guid Id, FundShape[] Funds);
    private sealed record FundShape(Guid Id, string Name, bool IsArchived);

    [Fact]
    public async Task UpdateFund_WhenFundIsArchived_ShouldReturnNoContent_And_BindIsArchived()
    {
        // Arrange
        await RegisterAndLogin();
        var budget = await CreateBudgetAsync();
        var food = budget.Funds.Single(x => x.Name == "Food").Id;

        // Act
        var response = await Client.PutAsJsonAsync($"/api/funds/{food}", new UpdateFundCommand(food, "Food", IsArchived: true));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        var updated = await Client.GetFromJsonAsync<BudgetShape>($"/api/budgets/{budget.Id}");
        updated!.Funds.Single(x => x.Id == food).IsArchived.ShouldBeTrue();
    }

    [Fact]
    public async Task UpdateFund_WhenNameChanges_ShouldBindName()
    {
        // Arrange
        await RegisterAndLogin();
        var budget = await CreateBudgetAsync();
        var food = budget.Funds.Single(x => x.Name == "Food").Id;

        // Act
        await Client.PutAsJsonAsync($"/api/funds/{food}", new UpdateFundCommand(food, "Groceries"));

        // Assert
        var updated = await Client.GetFromJsonAsync<BudgetShape>($"/api/budgets/{budget.Id}");
        updated!.Funds.Single(x => x.Id == food).Name.ShouldBe("Groceries");
    }

    [Fact]
    public async Task UpdateFund_WhenRouteIdDiffers_ShouldReturnBadRequest()
    {
        // Arrange
        await RegisterAndLogin();
        var budget = await CreateBudgetAsync();
        var food = budget.Funds.Single(x => x.Name == "Food").Id;

        // Act
        var response = await Client.PutAsJsonAsync($"/api/funds/{Guid.NewGuid()}", new UpdateFundCommand(food, "Groceries"));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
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
