using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BudgetManager.Application.Commands;
using BudgetManager.Application.Models;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Api.Budgets;

public class AllocationTemplatesTests(ITestOutputHelper testOutputHelper, ApiFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private sealed record BudgetShape(Guid Id, FundShape[] Funds);
    private sealed record FundShape(Guid Id, string Name);

    [Fact]
    public async Task AllocationTemplates_WhenTemplateIsCreatedReadUpdatedAndDeleted_201_200_204_204()
    {
        // Arrange
        await RegisterAndLogin();
        var budget = await CreateBudgetAsync();
        var food = budget.Funds.Single(x => x.Name == "Food").Id;
        var flights = budget.Funds.Single(x => x.Name == "Flights").Id;

        // Act
        var post = await Client.PostAsJsonAsync($"/api/budgets/{budget.Id}/allocationTemplates", new
        {
            budgetId = budget.Id,
            name = "Salary",
            steps = new object[]
            {
                new { fundId = food, sequence = 0, type = 0, value = 500 },
                new { fundId = food, sequence = 1, type = 1, value = 10 },
                new { fundId = flights, sequence = 2, type = 2 },
            }
        });
        var id = await post.Content.ReadFromJsonAsync<Guid>();
        var get = await Client.GetAsync($"/api/budgets/{budget.Id}/allocationTemplates");
        var put = await Client.PutAsJsonAsync($"/api/budgets/{budget.Id}/allocationTemplates/{id}", new
        {
            id,
            name = "Renamed",
            steps = new object[] { new { fundId = flights, sequence = 0, type = 2 } }
        });
        var getAfterUpdate = await Client.GetFromJsonAsync<AllocationTemplateDTO[]>($"/api/budgets/{budget.Id}/allocationTemplates");
        var delete = await Client.DeleteAsync($"/api/budgets/{budget.Id}/allocationTemplates/{id}");
        var getAfterDelete = await Client.GetAsync($"/api/budgets/{budget.Id}/allocationTemplates");

        // Assert
        post.StatusCode.ShouldBe(HttpStatusCode.Created, await post.Content.ReadAsStringAsync());
        get.StatusCode.ShouldBe(HttpStatusCode.OK, await get.Content.ReadAsStringAsync());
        using var json = JsonDocument.Parse(await get.Content.ReadAsStringAsync());
        var template = json.RootElement.EnumerateArray().ShouldHaveSingleItem();
        template.GetProperty("id").GetGuid().ShouldBe(id);
        template.GetProperty("name").GetString().ShouldBe("Salary");
        template.GetProperty("minimumAmount").GetDecimal().ShouldBe(500);
        var steps = template.GetProperty("steps").EnumerateArray().ToArray();
        steps.Length.ShouldBe(3);
        steps[0].GetProperty("fundId").GetGuid().ShouldBe(food);
        steps[0].GetProperty("fundName").GetString().ShouldBe("Food");
        steps[0].GetProperty("type").GetInt32().ShouldBe(0);
        steps[0].GetProperty("value").GetDecimal().ShouldBe(500);
        steps[1].GetProperty("type").GetInt32().ShouldBe(1);
        steps[1].GetProperty("value").GetDecimal().ShouldBe(10);
        steps[2].GetProperty("type").GetInt32().ShouldBe(2);
        steps[2].GetProperty("value").ValueKind.ShouldBe(JsonValueKind.Null);

        put.StatusCode.ShouldBe(HttpStatusCode.NoContent, await put.Content.ReadAsStringAsync());
        var updated = getAfterUpdate.ShouldNotBeNull().ShouldHaveSingleItem();
        updated.Name.ShouldBe("Renamed");
        updated.Steps.ShouldHaveSingleItem().FundId.ShouldBe(flights);

        delete.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await getAfterDelete.Content.ReadAsStringAsync()).ShouldBe("[]");
    }

    [Fact]
    public async Task DeleteAllocationTemplate_WhenBudgetBelongsToAnotherUser_403()
    {
        // Arrange
        await RegisterAndLogin();
        var budget = await CreateBudgetAsync();

        await RegisterAndLogin();

        // Act
        var response = await Client.DeleteAsync($"/api/budgets/{budget.Id}/allocationTemplates/{Guid.NewGuid()}");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private async Task<BudgetShape> CreateBudgetAsync()
    {
        var createResponse = await Client.PostAsJsonAsync("/api/budgets", new CreateBudgetCommand(
            "[budget name]",
            [new CreateFundDTO("Food"), new CreateFundDTO("Rent"), new CreateFundDTO("Flights")],
            [new(new(0, "EUR"), "[account name]")]));
        createResponse.StatusCode.ShouldBe(HttpStatusCode.Created, await createResponse.Content.ReadAsStringAsync());
        var budgetId = await createResponse.Content.ReadFromJsonAsync<Guid>();
        return (await Client.GetFromJsonAsync<BudgetShape>($"/api/budgets/{budgetId}"))!;
    }
}
