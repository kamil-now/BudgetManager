using System.Net;
using System.Net.Http.Json;
using BudgetManager.Application.Commands;
using BudgetManager.Application.Models;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Api.Accounts;

public class UpdateAccountTests(ITestOutputHelper testOutputHelper, ApiFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private sealed record BudgetShape(Guid Id, AccountShape[] Accounts);
    private sealed record AccountShape(Guid Id, string Name);

    [Fact]
    public async Task UpdateAccount_WhenValid_204_AndRenamesIt()
    {
        // Arrange
        await RegisterAndLogin();
        var budget = await CreateBudgetAsync();
        var accountId = budget.Accounts.Single().Id;

        // Act
        var response = await Client.PutAsJsonAsync($"/api/accounts/{accountId}", new { id = accountId, name = "Bank" });

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        var account = await Client.GetFromJsonAsync<AccountShape>($"/api/accounts/{accountId}");
        account.ShouldNotBeNull().Name.ShouldBe("Bank");
    }

    [Fact]
    public async Task UpdateAccount_WhenNameIsEmpty_422()
    {
        // Arrange
        await RegisterAndLogin();
        var budget = await CreateBudgetAsync();
        var accountId = budget.Accounts.Single().Id;

        // Act
        var response = await Client.PutAsJsonAsync($"/api/accounts/{accountId}", new { id = accountId, name = "" });

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task UpdateInitialBalance_WhenRequestIsValid_204()
    {
        // Arrange
        await RegisterAndLogin();
        var budget = await CreateBudgetAsync();
        var accountId = budget.Accounts.Single().Id;
        var initialBalance = await DbContext.AccountTransactions.AsNoTracking().SingleAsync(x => x.AccountId == accountId);

        // Act
        var response = await Client.PutAsJsonAsync($"/api/accounts/{accountId}/initialBalance/{initialBalance.Id}",
            new UpdateInitialBalanceCommand(initialBalance.Id, accountId, new(-50, "EUR"), "Overdraft"));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
    }

    private async Task<BudgetShape> CreateBudgetAsync()
    {
        var createResponse = await Client.PostAsJsonAsync("/api/budgets", new CreateBudgetCommand(
            "[budget name]",
            [new CreateFundDTO("Food")],
            [new(new(0, "EUR"), "[account name]")]));
        createResponse.StatusCode.ShouldBe(HttpStatusCode.Created, await createResponse.Content.ReadAsStringAsync());
        var budgetId = await createResponse.Content.ReadFromJsonAsync<Guid>();
        return (await Client.GetFromJsonAsync<BudgetShape>($"/api/budgets/{budgetId}"))!;
    }
}
