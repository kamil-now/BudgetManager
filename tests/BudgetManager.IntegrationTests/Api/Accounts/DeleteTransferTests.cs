using System.Net;
using System.Net.Http.Json;
using BudgetManager.Application.Commands;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Api.Accounts;

public class DeleteTransferTests(ITestOutputHelper testOutputHelper, ApiFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    [Fact]
    public async Task DeleteTransfer_WhenExchangeBelongsToUser_204()
    {
        // Arrange
        await RegisterAndLogin();
        var accountId = await CreateBudgetAndGetAccountIdAsync();
        var transferId = await CreateExchangeAsync(accountId);

        // Act
        var response = await Client.DeleteAsync($"/api/accounts/{accountId}/transfer/{transferId}");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        (await Client.GetAsync($"/api/accounts/{accountId}/transfer/{transferId}")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private async Task<Guid> CreateExchangeAsync(Guid accountId)
    {
        var response = await Client.PostAsJsonAsync(
            $"/api/accounts/{accountId}/currencyExchange",
            new CreateCurrencyExchangeCommand(accountId, null, new(90, "EUR"), new(100, "USD"), DateTimeOffset.UtcNow, null));
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<Guid>();
    }

    private async Task<Guid> CreateBudgetAndGetAccountIdAsync()
    {
        var createResponse = await Client.PostAsJsonAsync("/api/budgets", Budgets.BudgetsControllerTests.ValidCommand);
        createResponse.StatusCode.ShouldBe(HttpStatusCode.Created, await createResponse.Content.ReadAsStringAsync());
        var budgetId = await createResponse.Content.ReadFromJsonAsync<Guid>();
        var budget = await Client.GetFromJsonAsync<BudgetShape>($"/api/budgets/{budgetId}");
        return budget!.Accounts.First().Id;
    }

    private sealed record BudgetShape(Guid Id, AccountShape[] Accounts);
    private sealed record AccountShape(Guid Id);
}
