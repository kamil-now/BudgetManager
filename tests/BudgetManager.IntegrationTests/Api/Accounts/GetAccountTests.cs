using System.Net;
using System.Net.Http.Json;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Api.Accounts;

public class GetAccountTests(ITestOutputHelper testOutputHelper, ApiFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private sealed record BudgetShape(Guid Id, AccountShape[] Accounts);
    private sealed record AccountShape(Guid Id);

    [Fact]
    public async Task GetAccount_WhenAccountBelongsToUser_200()
    {
        // Arrange
        await RegisterAndLogin();
        var accountId = await CreateBudgetAndGetAccountId();

        // Act
        var response = await Client.GetAsync($"/api/accounts/{accountId}");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var account = await response.Content.ReadFromJsonAsync<AccountShape>();
        account.ShouldNotBeNull();
        account.Id.ShouldBe(accountId);
    }

    [Fact]
    public async Task GetAccount_WhenAccountBelongsToAnotherUser_403()
    {
        // Arrange
        await RegisterAndLogin();
        var accountId = await CreateBudgetAndGetAccountId();

        await RegisterAndLogin();

        // Act
        var response = await Client.GetAsync($"/api/accounts/{accountId}");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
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
