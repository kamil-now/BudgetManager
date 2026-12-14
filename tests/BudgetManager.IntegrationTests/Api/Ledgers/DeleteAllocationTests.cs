using System.Net;
using System.Net.Http.Json;
using BudgetManager.Application.Commands;
using BudgetManager.Application.Models;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Api.Ledgers;

public class DeleteAllocationTests(ITestOutputHelper testOutputHelper, ApiFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private sealed record LedgerShape(Guid Id, BudgetShape[] Budgets, AccountShape[] Accounts);
    private sealed record BudgetShape(Guid Id, FundShape[] Funds);
    private sealed record FundShape(Guid Id, string Name);
    private sealed record AccountShape(Guid Id);

    [Fact]
    public async Task DeleteAllocation_WhenIdIsAnAllocationGroup_204()
    {
        // Arrange
        await RegisterAndLogin();
        var ledger = await CreateLedgerWithIncomeAsync();
        var allocationId = await AllocateAsync(ledger);

        // Act
        var response = await Client.DeleteAsync($"/api/ledgers/{ledger.Id}/allocations/{allocationId}");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
    }

    private static Guid Food(LedgerShape ledger) => ledger.Budgets.Single().Funds.Single(x => x.Name == "Food").Id;

    private static object Lines(Guid fundId) => new { lines = new object[] { new { fundId, sequence = 0, type = 0, amount = 25m }, new { fundId, sequence = 1, type = 2 } } };

    private async Task<Guid> AllocateAsync(LedgerShape ledger)
    {
        var response = await Client.PostAsJsonAsync($"/api/ledgers/{ledger.Id}/allocations", new { currency = "EUR", allocation = Lines(Food(ledger)) });
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<Guid>();
    }

    private async Task<LedgerShape> CreateLedgerWithIncomeAsync()
    {
        var createResponse = await Client.PostAsJsonAsync("/api/ledgers", new CreateLedgerCommand(
            "[ledger name]",
            [new("[budget name]", [new CreateFundDTO("Food")])],
            [new(new(0, "EUR"), "[account name]")]));
        createResponse.StatusCode.ShouldBe(HttpStatusCode.OK, await createResponse.Content.ReadAsStringAsync());
        var ledgerId = await createResponse.Content.ReadFromJsonAsync<Guid>();
        var ledger = (await Client.GetFromJsonAsync<LedgerShape>($"/api/ledgers/{ledgerId}"))!;

        var accountId = ledger.Accounts.Single().Id;
        var income = await Client.PostAsJsonAsync($"/api/accounts/{accountId}/transaction",
            new CreateAccountTransactionCommand(accountId, new(100, "EUR"), DateTimeOffset.UtcNow, "Salary"));
        income.StatusCode.ShouldBe(HttpStatusCode.Created, await income.Content.ReadAsStringAsync());

        return ledger;
    }
}
