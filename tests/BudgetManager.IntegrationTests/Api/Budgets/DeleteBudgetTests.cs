using System.Net;
using System.Net.Http.Json;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Api.Budgets;

public class DeleteBudgetTests(ITestOutputHelper testOutputHelper, ApiFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private sealed record LedgerShape(Guid Id, BudgetShape[] Budgets);
    private sealed record BudgetShape(Guid Id, FundShape[] Funds);
    private sealed record FundShape(Guid Id);

    [Fact]
    public async Task DeleteBudget_WhenUserIsUnauthorized_401()
    {
        // Arrange
        SignOut();

        // Act
        var response = await Client.DeleteAsync($"/api/budgets/{Guid.NewGuid()}");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task DeleteBudget_WhenOwnBudget_204()
    {
        // Arrange
        await RegisterAndLogin();
        var ledger = await CreateLedgerAsync();

        // Act
        var response = await Client.DeleteAsync($"/api/budgets/{ledger.Budgets.Single().Id}");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        (await Client.GetAsync($"/api/budgets/{ledger.Budgets.Single().Id}")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task DeleteBudget_WhenBudgetBelongsToAnotherUser_403()
    {
        // Arrange
        await RegisterAndLogin();
        var ledger = await CreateLedgerAsync();

        await RegisterAndLogin();

        // Act
        var response = await Client.DeleteAsync($"/api/budgets/{ledger.Budgets.Single().Id}");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task DeleteBudget_WhenTemplateUsesItsFund_422()
    {
        // Arrange
        await RegisterAndLogin();
        var ledger = await CreateLedgerAsync();
        var fund = ledger.Budgets.Single().Funds.Single().Id;
        var template = await Client.PostAsJsonAsync($"/api/ledgers/{ledger.Id}/allocationTemplates", new
        {
            name = "Salary",
            lines = new object[] { new { fundId = fund, sequence = 0, type = 2 } }
        });
        template.StatusCode.ShouldBe(HttpStatusCode.Created, await template.Content.ReadAsStringAsync());

        // Act
        var response = await Client.DeleteAsync($"/api/budgets/{ledger.Budgets.Single().Id}");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
    }

    private async Task<LedgerShape> CreateLedgerAsync()
    {
        var createResponse = await Client.PostAsJsonAsync("/api/ledgers", Ledgers.LedgersControllerTests.ValidCommand);
        createResponse.StatusCode.ShouldBe(HttpStatusCode.OK, await createResponse.Content.ReadAsStringAsync());
        var ledgerId = await createResponse.Content.ReadFromJsonAsync<Guid>();
        return (await Client.GetFromJsonAsync<LedgerShape>($"/api/ledgers/{ledgerId}"))!;
    }
}
