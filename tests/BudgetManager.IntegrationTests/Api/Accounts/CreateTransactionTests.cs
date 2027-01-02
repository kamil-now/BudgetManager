using System.Net;
using System.Net.Http.Json;
using BudgetManager.Application.Commands;
using BudgetManager.Application.Models;
using BudgetManager.Domain.Enums;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Api.Accounts;

public class CreateTransactionTests(ITestOutputHelper testOutputHelper, ApiFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private sealed record BudgetShape(Guid Id, FundShape[] Funds, AccountShape[] Accounts);
    private sealed record FundShape(Guid Id, string Name);
    private sealed record AccountShape(Guid Id);

    [Fact]
    public async Task CreateTransaction_WhenExpenseIsPaidFromFund_201_AndTransactionReturnsFundId()
    {
        // Arrange
        await RegisterAndLogin();
        var budget = await CreateBudgetAsync();
        var accountId = budget.Accounts.Single().Id;
        var food = FundId(budget, "Food");

        // Act
        var response = await Client.PostAsJsonAsync($"/api/accounts/{accountId}/transaction",
            new CreateExpenseCommand(new(-30, "EUR"), accountId, food, DateTimeOffset.UtcNow, "Groceries"));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        var id = await response.Content.ReadFromJsonAsync<Guid>();
        var transaction = await Client.GetFromJsonAsync<AccountTransactionDTO>($"/api/accounts/{accountId}/transaction/{id}");
        transaction.ShouldNotBeNull().FundId.ShouldBe(food);
    }

    [Fact]
    public async Task UpdateTransaction_WhenRequestIsValid_204()
    {
        // Arrange
        await RegisterAndLogin();
        var budget = await CreateBudgetAsync();
        var accountId = budget.Accounts.Single().Id;
        var food = FundId(budget, "Food");
        var create = await Client.PostAsJsonAsync($"/api/accounts/{accountId}/transaction",
            new CreateExpenseCommand(new(-30, "EUR"), accountId, food, DateTimeOffset.UtcNow, "Groceries"));
        create.StatusCode.ShouldBe(HttpStatusCode.Created, await create.Content.ReadAsStringAsync());
        var id = await create.Content.ReadFromJsonAsync<Guid>();

        // Act
        var response = await Client.PutAsJsonAsync($"/api/accounts/{accountId}/transaction/{id}",
            new UpdateExpenseCommand(id, accountId, food, new(-40, "EUR"), DateTimeOffset.UtcNow, "Groceries"));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task CreateIncome_WhenRequestIsValid_201_AndTransactionReturnsItsSteps()
    {
        // Arrange
        await RegisterAndLogin();
        var budget = await CreateBudgetAsync();
        var accountId = budget.Accounts.Single().Id;
        var food = FundId(budget, "Food");

        // Act
        var response = await Client.PostAsJsonAsync($"/api/accounts/{accountId}/income",
            new CreateIncomeCommand(new(100, "EUR"), accountId, [new(food, 0, AllocationStepType.Remainder)], DateTimeOffset.UtcNow, "Salary"));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        var id = await response.Content.ReadFromJsonAsync<Guid>();
        var transaction = await Client.GetFromJsonAsync<AccountTransactionDTO>($"/api/accounts/{accountId}/transaction/{id}");
        transaction.ShouldNotBeNull().Steps.ShouldHaveSingleItem().FundId.ShouldBe(food);
    }

    [Fact]
    public async Task UpdateIncome_WhenRequestIsValid_ShouldReturnNoContent_And_BindThePosition()
    {
        // Arrange
        await RegisterAndLogin();
        var budget = await CreateBudgetAsync();
        var accountId = budget.Accounts.Single().Id;
        AllocationStepDTO[] steps = [new(FundId(budget, "Food"), 0, AllocationStepType.Remainder)];
        var create = await Client.PostAsJsonAsync($"/api/accounts/{accountId}/income",
            new CreateIncomeCommand(new(100, "EUR"), accountId, steps, DateTimeOffset.UtcNow, "Salary"));
        create.StatusCode.ShouldBe(HttpStatusCode.Created, await create.Content.ReadAsStringAsync());
        var id = await create.Content.ReadFromJsonAsync<Guid>();
        var createPosition = await Client.PostAsJsonAsync("/api/positions",
            new CreatePositionCommand(accountId, FundId(budget, "Food"), "Bond", DateTimeOffset.UtcNow.AddDays(-1), new(10, "EUR")));
        createPosition.StatusCode.ShouldBe(HttpStatusCode.Created, await createPosition.Content.ReadAsStringAsync());
        var positionId = await createPosition.Content.ReadFromJsonAsync<Guid>();

        // Act
        var response = await Client.PutAsJsonAsync($"/api/accounts/{accountId}/income/{id}",
            new UpdateIncomeCommand(id, accountId, new(120, "EUR"), DateTimeOffset.UtcNow, "Salary", steps, positionId));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        var transaction = await Client.GetFromJsonAsync<AccountTransactionDTO>($"/api/accounts/{accountId}/transaction/{id}");
        transaction.ShouldNotBeNull().PositionId.ShouldBe(positionId);
    }

    private static Guid FundId(BudgetShape budget, string name)
        => budget.Funds.Single(x => x.Name == name).Id;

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
