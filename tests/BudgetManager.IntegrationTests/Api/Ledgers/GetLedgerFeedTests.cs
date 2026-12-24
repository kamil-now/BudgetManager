using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BudgetManager.Application.Commands;
using BudgetManager.Application.Models;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Api.Ledgers;

public class GetLedgerFeedTests(ITestOutputHelper testOutputHelper, ApiFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private sealed record LedgerShape(Guid Id, BudgetShape[] Budgets, AccountShape[] Accounts);
    private sealed record BudgetShape(FundShape[] Funds);
    private sealed record FundShape(Guid Id);
    private sealed record AccountShape(Guid Id);

    [Fact]
    public async Task GetLedgerFeed_WhenLedgerHasTransactions_200_WithCamelCasePageAndNumericTypes()
    {
        // Arrange
        await RegisterAndLogin();
        var ledger = await CreateLedgerAsync();
        await CreateExpenseAsync(ledger, 40, DateTimeOffset.UtcNow.AddDays(-1));
        var expenseId = await CreateExpenseAsync(ledger, 100, DateTimeOffset.UtcNow);

        // Act
        var response = await Client.GetAsync($"/api/ledgers/{ledger.Id}/feed?limit=1");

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
    public async Task GetLedgerFeed_WhenTypesAreRepeatedQueryParameters_200_WithOnlyThoseTypes()
    {
        // Arrange
        await RegisterAndLogin();
        var ledger = await CreateLedgerAsync();
        var account = await Client.PostAsJsonAsync("/api/accounts", new CreateAccountCommand(ledger.Id, new(100, "EUR"), "Bank"));
        account.StatusCode.ShouldBe(HttpStatusCode.Created, await account.Content.ReadAsStringAsync());
        var expenseId = await CreateExpenseAsync(ledger, 40, DateTimeOffset.UtcNow);

        // Act
        var response = await Client.GetAsync($"/api/ledgers/{ledger.Id}/feed?types=Expense&types=Transfer");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var page = await response.Content.ReadFromJsonAsync<LedgerFeedDTO>();
        page.ShouldNotBeNull().Items.ShouldHaveSingleItem().Id.ShouldBe(expenseId);
    }

    private async Task<Guid> CreateExpenseAsync(LedgerShape ledger, decimal amount, DateTimeOffset date)
    {
        var accountId = ledger.Accounts.Single().Id;
        var response = await Client.PostAsJsonAsync($"/api/accounts/{accountId}/transaction",
            new CreateExpenseCommand(new(-amount, "EUR"), accountId, ledger.Budgets.Single().Funds.Single().Id, date, "Groceries"));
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
