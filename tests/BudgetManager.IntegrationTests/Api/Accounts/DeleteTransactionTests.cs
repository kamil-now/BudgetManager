using System.Net;
using System.Net.Http.Json;
using BudgetManager.Application.Commands;
using BudgetManager.Application.Models;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Api.Accounts;

public class DeleteTransactionTests(ITestOutputHelper testOutputHelper, ApiFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private sealed record LedgerShape(Guid Id, BudgetShape[] Budgets, AccountShape[] Accounts);
    private sealed record BudgetShape(FundShape[] Funds);
    private sealed record FundShape(Guid Id);
    private sealed record AccountShape(Guid Id);

    [Fact]
    public async Task DeleteTransaction_WhenTransactionBelongsToUser_204()
    {
        // Arrange
        await RegisterAndLogin();
        var ledger = await CreateLedgerAsync();
        var accountId = ledger.Accounts.Single().Id;
        var transactionId = await CreateTransactionAsync(accountId, ledger.Budgets.Single().Funds.Single().Id);

        // Act
        var response = await Client.DeleteAsync($"/api/accounts/{accountId}/transaction/{transactionId}");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        (await Client.GetAsync($"/api/accounts/{accountId}/transaction/{transactionId}")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private async Task<Guid> CreateTransactionAsync(Guid accountId, Guid fundId)
    {
        var response = await Client.PostAsJsonAsync($"/api/accounts/{accountId}/transaction",
            new CreateExpenseCommand(new(-40, "EUR"), accountId, fundId, DateTimeOffset.UtcNow, "Groceries"));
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
