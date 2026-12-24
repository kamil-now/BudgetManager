using System.Net;
using System.Net.Http.Json;
using BudgetManager.Application.Commands;
using BudgetManager.Application.Models;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Api.Ledgers;

public class CreateAllocationTests(ITestOutputHelper testOutputHelper, ApiFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private sealed record LedgerShape(Guid Id, BudgetShape[] Budgets);
    private sealed record BudgetShape(Guid Id, FundShape[] Funds);
    private sealed record FundShape(Guid Id, string Name);

    private static string Url(Guid ledgerId) => $"/api/ledgers/{ledgerId}/allocations";

    private static object Body(Guid ledgerId, Guid fundId) => new
    {
        ledgerId,
        currency = "EUR",
        amount = 25m,
        steps = new[] { new { fundId, sequence = 0, type = 2 } }
    };

    [Fact]
    public async Task CreateAllocation_WhenRequestIsValid_201_WithAllocationId()
    {
        // Arrange
        await RegisterAndLogin();
        var ledger = await CreateLedgerAsync();

        // Act
        var response = await Client.PostAsJsonAsync(Url(ledger.Id), Body(ledger.Id, Food(ledger)));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        (await response.Content.ReadFromJsonAsync<Guid>()).ShouldNotBe(Guid.Empty);
    }

    private static Guid Food(LedgerShape ledger) => ledger.Budgets.Single().Funds.Single(x => x.Name == "Food").Id;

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
