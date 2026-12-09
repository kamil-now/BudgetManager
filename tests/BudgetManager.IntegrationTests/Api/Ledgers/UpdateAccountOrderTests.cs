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
    public async Task UpdateAccountOrder_WhenUserIsUnauthorized_401()
    {
        // Arrange
        SignOut();

        // Act
        var response = await Client.PutAsJsonAsync($"/api/ledgers/{Guid.NewGuid()}/accountOrder", new { accountIds = Array.Empty<Guid>() });

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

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

    [Fact]
    public async Task UpdateAccountOrder_WhenAccountIsLeftOut_422()
    {
        // Arrange
        await RegisterAndLogin();
        var ledger = await CreateLedgerAsync();

        // Act
        var response = await Client.PutAsJsonAsync($"/api/ledgers/{ledger.Id}/accountOrder", new { ledgerId = ledger.Id, accountIds = new[] { ledger.Accounts[0].Id } });

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task UpdateAccountOrder_WhenLedgerBelongsToAnotherUser_403()
    {
        // Arrange
        await RegisterAndLogin();
        var ledger = await CreateLedgerAsync();

        await RegisterAndLogin();

        // Act
        var response = await Client.PutAsJsonAsync($"/api/ledgers/{ledger.Id}/accountOrder", new { ledgerId = ledger.Id, accountIds = ledger.Accounts.Select(x => x.Id) });

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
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
