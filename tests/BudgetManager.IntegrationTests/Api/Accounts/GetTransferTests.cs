using System.Net;
using System.Net.Http.Json;
using BudgetManager.Application.Commands;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Api.Accounts;

public class GetTransferTests(ITestOutputHelper testOutputHelper, ApiFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private sealed record BudgetShape(Guid Id, AccountShape[] Accounts);
    private sealed record AccountShape(Guid Id);
    private sealed record TransferShape(Guid Id, Guid AccountId, Guid? TargetAccountId);

    [Fact]
    public async Task GetTransfer_WhenExchangeBelongsToUser_200()
    {
        // Arrange
        await RegisterAndLogin();
        var accountId = await CreateBudgetAndGetAccountId();
        var transferId = await CreateExchange(accountId);

        // Act
        var response = await Client.GetAsync($"/api/accounts/{accountId}/transfer/{transferId}");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var transfer = await response.Content.ReadFromJsonAsync<TransferShape>();
        transfer.ShouldNotBeNull();
        transfer.Id.ShouldBe(transferId);
        transfer.AccountId.ShouldBe(accountId);
    }

    private async Task<Guid> CreateExchange(Guid accountId)
    {
        var response = await Client.PostAsJsonAsync(
            $"/api/accounts/{accountId}/currencyExchange",
            new CreateCurrencyExchangeCommand(accountId, null, new(90, "EUR"), new(100, "USD"), DateTimeOffset.UtcNow, null));
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<Guid>();
    }

    private async Task<Guid> CreateBudgetAndGetAccountId()
    {
        var createResponse = await Client.PostAsJsonAsync("/api/budgets", Budgets.BudgetsControllerTests.ValidCommand);
        createResponse.StatusCode.ShouldBe(HttpStatusCode.Created, await createResponse.Content.ReadAsStringAsync());
        var budgetId = await createResponse.Content.ReadFromJsonAsync<Guid>();
        var getResponse = await Client.GetAsync($"/api/budgets/{budgetId}");
        getResponse.StatusCode.ShouldBe(HttpStatusCode.OK, await getResponse.Content.ReadAsStringAsync());
        var budget = await getResponse.Content.ReadFromJsonAsync<BudgetShape>();
        return budget!.Accounts.First().Id;
    }
}
