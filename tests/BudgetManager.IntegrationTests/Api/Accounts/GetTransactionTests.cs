using System.Net;
using System.Net.Http.Json;
using BudgetManager.Application.Commands;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Api.Accounts;

public class GetTransactionTests(ITestOutputHelper testOutputHelper, ApiFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private sealed record LedgerShape(Guid Id, BudgetShape[] Budgets, AccountShape[] Accounts);
    private sealed record BudgetShape(FundShape[] Funds);
    private sealed record FundShape(Guid Id);
    private sealed record AccountShape(Guid Id);
    private sealed record TransactionShape(Guid Id, Guid AccountId, string? Title);

    [Fact]
    public async Task GetTransaction_WhenTransactionBelongsToUser_200()
    {
        // Arrange
        await RegisterAndLogin();
        var ledger = await CreateLedger();
        var accountId = ledger.Accounts.Single().Id;
        var transactionId = await CreateTransaction(accountId, ledger.Budgets.Single().Funds.Single().Id);

        // Act
        var response = await Client.GetAsync($"/api/accounts/{accountId}/transaction/{transactionId}");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var transaction = await response.Content.ReadFromJsonAsync<TransactionShape>();
        transaction.ShouldNotBeNull();
        transaction.Id.ShouldBe(transactionId);
        transaction.AccountId.ShouldBe(accountId);
        transaction.Title.ShouldBe("Groceries");
    }

    private async Task<Guid> CreateTransaction(Guid accountId, Guid fundId)
    {
        var response = await Client.PostAsJsonAsync(
            $"/api/accounts/{accountId}/transaction",
            new CreateExpenseCommand(new(-25, "EUR"), accountId, fundId, DateTimeOffset.UtcNow, "Groceries"));
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<Guid>();
    }

    private async Task<LedgerShape> CreateLedger()
    {
        var createResponse = await Client.PostAsJsonAsync("/api/ledgers", Ledgers.LedgersControllerTests.ValidCommand);
        createResponse.StatusCode.ShouldBe(HttpStatusCode.Created, await createResponse.Content.ReadAsStringAsync());
        var ledgerId = await createResponse.Content.ReadFromJsonAsync<Guid>();
        return (await Client.GetFromJsonAsync<LedgerShape>($"/api/ledgers/{ledgerId}"))!;
    }
}
