using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Api.Users;

public class UserDataTests(ITestOutputHelper testOutputHelper, ApiFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private const string ExportUrl = "/api/users/me/export";

    [Fact]
    public async Task ExportUserData_WhenUserHasLedger_ShouldReturnJsonAttachment()
    {
        // Arrange
        await RegisterAndLogin();
        (await Client.PostAsJsonAsync("/api/ledgers", Ledgers.LedgersControllerTests.ValidCommand)).StatusCode.ShouldBe(HttpStatusCode.Created);

        // Act
        var response = await Client.GetAsync(ExportUrl);

        // Assert
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
        response.ShouldSatisfyAllConditions(
            x => x.StatusCode.ShouldBe(HttpStatusCode.OK),
            x => x.Content.Headers.ContentType!.MediaType.ShouldBe("application/json"),
            x => x.Content.Headers.ContentDisposition!.DispositionType.ShouldBe("attachment"),
            x => x.Content.Headers.ContentDisposition!.FileName!.ShouldMatch(@"^budget-manager-export-\d{4}-\d{2}-\d{2}\.json$"),
            x => body["formatVersion"]!.GetValue<int>().ShouldBe(1),
            x => body["data"]!["ledgers"]![0]!["name"]!.GetValue<string>().ShouldBe("[ledger name]"));
    }
}
