using System.Net;
using System.Net.Http.Json;
using BudgetManager.Application.Commands;
using BudgetManager.Application.Models;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Api.Ledgers;

public class UpdateAccountOrderTests(ITestOutputHelper testOutputHelper, ApiFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private sealed record LedgerShape(Guid Id, AccountShape[] Accounts);
    private sealed record AccountShape(Guid Id, string Name);

    [Fact]
    public async Task UpdateAccountOrder_WhenValid_204_AndListsAccountsInThatOrder()
    {
        // Arrange
        await RegisterAndLogin();
        var ledger = await CreateLedgerAsync();
        var ids = ledger.Accounts.Select(x => x.Id).Reverse().ToArray();

        // Act
        var response = await Client.PutAsJsonAsync($"/api/ledgers/{ledger.Id}/accountOrder", new { ledgerId = ledger.Id, accountIds = ids });

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        var updated = await Client.GetFromJsonAsync<LedgerShape>($"/api/ledgers/{ledger.Id}");
        updated.ShouldNotBeNull().Accounts.Select(x => x.Id).ShouldBe(ids);
    }

    private async Task<LedgerShape> CreateLedgerAsync()
    {
        var createResponse = await Client.PostAsJsonAsync("/api/ledgers", new CreateLedgerCommand(
            "[ledger name]",
            [new("[budget name]", [new CreateFundDTO("Food")])],
            [new(new(0, "EUR"), "First"), new(new(0, "EUR"), "Second")]));
        createResponse.StatusCode.ShouldBe(HttpStatusCode.OK, await createResponse.Content.ReadAsStringAsync());
        var ledgerId = await createResponse.Content.ReadFromJsonAsync<Guid>();
        return (await Client.GetFromJsonAsync<LedgerShape>($"/api/ledgers/{ledgerId}"))!;
    }
}
