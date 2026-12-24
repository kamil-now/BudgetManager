using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BudgetManager.Application.Commands;
using BudgetManager.Application.Models;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Api.Ledgers;

public class UpdateAllocationTests(ITestOutputHelper testOutputHelper, ApiFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private sealed record LedgerShape(Guid Id, BudgetShape[] Budgets);
    private sealed record BudgetShape(Guid Id, FundShape[] Funds);
    private sealed record FundShape(Guid Id, string Name);

    private static string Url(Guid ledgerId, Guid allocationId) => $"/api/ledgers/{ledgerId}/allocations/{allocationId}";

    private static object Body(Guid id, Guid fundId, decimal amount) => new
    {
        id,
        currency = "EUR",
        amount,
        steps = new[] { new { fundId, sequence = 0, type = 2 } },
        date = new DateTimeOffset(2026, 4, 2, 0, 0, 0, TimeSpan.Zero)
    };

    [Fact]
    public async Task UpdateAllocation_WhenRequestIsValid_204_AndReplacesTheAllocation()
    {
        // Arrange
        await RegisterAndLogin();
        var ledger = await CreateLedgerAsync();
        var allocationId = await AllocateAsync(ledger, 25);

        // Act
        var response = await Client.PutAsJsonAsync(Url(ledger.Id, allocationId), Body(allocationId, Food(ledger), 40));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        var feed = await Client.GetFromJsonAsync<JsonElement>($"/api/ledgers/{ledger.Id}/feed?types=4");
        var item = feed.GetProperty("items").EnumerateArray().ShouldHaveSingleItem();
        item.GetProperty("id").GetGuid().ShouldBe(allocationId);
        item.GetProperty("value").GetProperty("amount").GetDecimal().ShouldBe(40);
    }

    private static Guid Food(LedgerShape ledger) => ledger.Budgets.Single().Funds.Single(x => x.Name == "Food").Id;

    private async Task<Guid> AllocateAsync(LedgerShape ledger, decimal amount)
    {
        var response = await Client.PostAsJsonAsync($"/api/ledgers/{ledger.Id}/allocations", new
        {
            ledgerId = ledger.Id,
            currency = "EUR",
            amount,
            steps = new[] { new { fundId = Food(ledger), sequence = 0, type = 2 } }
        });
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<Guid>();
    }

    private async Task<LedgerShape> CreateLedgerAsync()
    {
        var createResponse = await Client.PostAsJsonAsync("/api/ledgers", new CreateLedgerCommand(
            "[ledger name]",
            [new("[budget name]", [new CreateFundDTO("Food")])],
            [new(new(0, "EUR"), "[account name]")]));
        createResponse.StatusCode.ShouldBe(HttpStatusCode.Created, await createResponse.Content.ReadAsStringAsync());
        var ledgerId = await createResponse.Content.ReadFromJsonAsync<Guid>();
        return (await Client.GetFromJsonAsync<LedgerShape>($"/api/ledgers/{ledgerId}"))!;
    }
}
