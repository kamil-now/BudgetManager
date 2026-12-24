using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BudgetManager.Application.Commands;
using BudgetManager.Application.Models;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Api.Ledgers;

public class AllocationTemplatesTests(ITestOutputHelper testOutputHelper, ApiFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private sealed record LedgerShape(Guid Id, BudgetShape[] Budgets);
    private sealed record BudgetShape(Guid Id, string Name, FundShape[] Funds);
    private sealed record FundShape(Guid Id, string Name);

    [Fact]
    public async Task AllocationTemplates_WhenTemplateIsCreatedReadUpdatedAndDeleted_201_200_204_204()
    {
        // Arrange
        await RegisterAndLogin();
        var ledger = await CreateLedgerAsync();
        var food = ledger.Budgets.Single(x => x.Name == "Home").Funds.Single(x => x.Name == "Food").Id;
        var flights = ledger.Budgets.Single(x => x.Name == "Travel").Funds.Single().Id;

        // Act
        var post = await Client.PostAsJsonAsync($"/api/ledgers/{ledger.Id}/allocationTemplates", new
        {
            ledgerId = ledger.Id,
            name = "Salary",
            steps = new object[]
            {
                new { fundId = food, sequence = 0, type = 0, value = 500 },
                new { fundId = food, sequence = 1, type = 1, value = 10 },
                new { fundId = flights, sequence = 2, type = 2 },
            }
        });
        var id = await post.Content.ReadFromJsonAsync<Guid>();
        var get = await Client.GetAsync($"/api/ledgers/{ledger.Id}/allocationTemplates");
        var put = await Client.PutAsJsonAsync($"/api/ledgers/{ledger.Id}/allocationTemplates/{id}", new
        {
            id,
            name = "Renamed",
            steps = new object[] { new { fundId = flights, sequence = 0, type = 2 } }
        });
        var getAfterUpdate = await Client.GetFromJsonAsync<AllocationTemplateDTO[]>($"/api/ledgers/{ledger.Id}/allocationTemplates");
        var delete = await Client.DeleteAsync($"/api/ledgers/{ledger.Id}/allocationTemplates/{id}");
        var getAfterDelete = await Client.GetAsync($"/api/ledgers/{ledger.Id}/allocationTemplates");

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
    public async Task DeleteAllocationTemplate_WhenLedgerBelongsToAnotherUser_403()
    {
        // Arrange
        await RegisterAndLogin();
        var ledger = await CreateLedgerAsync();

        await RegisterAndLogin();

        // Act
        var response = await Client.DeleteAsync($"/api/ledgers/{ledger.Id}/allocationTemplates/{Guid.NewGuid()}");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private async Task<LedgerShape> CreateLedgerAsync()
    {
        var createResponse = await Client.PostAsJsonAsync("/api/ledgers", new CreateLedgerCommand(
            "[ledger name]",
            [
                new("Home", [new CreateFundDTO("Food"), new CreateFundDTO("Rent")]),
                new("Travel", [new CreateFundDTO("Flights")])
            ],
            [new(new(0, "EUR"), "[account name]")]));
        createResponse.StatusCode.ShouldBe(HttpStatusCode.Created, await createResponse.Content.ReadAsStringAsync());
        var ledgerId = await createResponse.Content.ReadFromJsonAsync<Guid>();
        return (await Client.GetFromJsonAsync<LedgerShape>($"/api/ledgers/{ledgerId}"))!;
    }
}
