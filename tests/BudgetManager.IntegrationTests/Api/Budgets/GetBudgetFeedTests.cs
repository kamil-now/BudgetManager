using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BudgetManager.Application.Commands;
using BudgetManager.Application.Models;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Api.Budgets;

public class GetBudgetFeedTests(ITestOutputHelper testOutputHelper, ApiFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private sealed record BudgetShape(Guid Id, FundShape[] Funds, AccountShape[] Accounts);
    private sealed record FundShape(Guid Id);
    private sealed record AccountShape(Guid Id);

    [Fact]
    public async Task GetBudgetFeed_WhenBudgetHasTransactions_200_WithCamelCasePageAndNumericTypes()
    {
        // Arrange
        await RegisterAndLogin();
        var budget = await CreateBudgetAsync();
        await CreateExpenseAsync(budget, 40, DateTimeOffset.UtcNow.AddDays(-1));
        var expenseId = await CreateExpenseAsync(budget, 100, DateTimeOffset.UtcNow);

        // Act
        var response = await Client.GetAsync($"/api/budgets/{budget.Id}/feed?limit=1");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        json.RootElement.GetProperty("total").GetInt32().ShouldBe(2);
        json.RootElement.GetProperty("offset").GetInt32().ShouldBe(0);
        json.RootElement.GetProperty("limit").GetInt32().ShouldBe(1);
        var item = json.RootElement.GetProperty("items").EnumerateArray().ShouldHaveSingleItem();
        item.GetProperty("id").GetGuid().ShouldBe(expenseId);
        item.GetProperty("type").GetInt32().ShouldBe(1);
        item.GetProperty("value").GetProperty("amount").GetDecimal().ShouldBe(-100);
        item.GetProperty("accountName").GetString().ShouldBe("[account name]");
        item.GetProperty("isInitial").GetBoolean().ShouldBeFalse();
        item.GetProperty("allocated").GetDecimal().ShouldBe(0);
        item.GetProperty("fundTransactions").GetArrayLength().ShouldBe(0);
    }

    [Fact]
    public async Task GetBudgetFeed_WhenTypesAreRepeatedQueryParameters_200_WithOnlyThoseTypes()
    {
        // Arrange
        await RegisterAndLogin();
        var budget = await CreateBudgetAsync();
        var account = await Client.PostAsJsonAsync("/api/accounts", new CreateAccountCommand(budget.Id, new(100, "EUR"), "Bank"));
        account.StatusCode.ShouldBe(HttpStatusCode.Created, await account.Content.ReadAsStringAsync());
        var expenseId = await CreateExpenseAsync(budget, 40, DateTimeOffset.UtcNow);

        // Act
        var response = await Client.GetAsync($"/api/budgets/{budget.Id}/feed?types=Expense&types=Transfer");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var page = await response.Content.ReadFromJsonAsync<BudgetFeedDTO>();
        page.ShouldNotBeNull().Items.ShouldHaveSingleItem().Id.ShouldBe(expenseId);
    }

    private async Task<Guid> CreateExpenseAsync(BudgetShape budget, decimal amount, DateTimeOffset date)
    {
        var accountId = budget.Accounts.Single().Id;
        var response = await Client.PostAsJsonAsync($"/api/accounts/{accountId}/transaction",
            new CreateExpenseCommand(new(-amount, "EUR"), accountId, budget.Funds.Single().Id, date, "Groceries"));
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<Guid>();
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
