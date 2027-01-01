using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Api.Users;

public class UserDataTests(ITestOutputHelper testOutputHelper, ApiFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private const string ExportUrl = "/api/users/me/export";
    private const string ImportUrl = "/api/users/me/import";

    [Fact]
    public async Task ExportUserData_WhenUserHasBudget_ShouldReturnJsonAttachment()
    {
        // Arrange
        await RegisterAndLogin();
        (await Client.PostAsJsonAsync("/api/budgets", Budgets.BudgetsControllerTests.ValidCommand)).StatusCode.ShouldBe(HttpStatusCode.Created);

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
            x => body["data"]!["budgets"]![0]!["name"]!.GetValue<string>().ShouldBe("[budget name]"));
    }

    [Fact]
    public async Task ImportUserData_WhenBodyIsExportedFile_ShouldReturnNoContent()
    {
        // Arrange
        await RegisterAndLogin();
        (await Client.PostAsJsonAsync("/api/budgets", Budgets.BudgetsControllerTests.ValidCommand)).StatusCode.ShouldBe(HttpStatusCode.Created);
        var file = await (await Client.GetAsync(ExportUrl)).Content.ReadAsByteArrayAsync();
        using var body = new ByteArrayContent(file);
        body.Headers.ContentType = new MediaTypeHeaderValue("application/json");

        // Act
        var response = await Client.PostAsync(ImportUrl, body);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ImportUserData_WhenBodyIsNotJson_ShouldReturnBadRequest()
    {
        // Arrange
        await RegisterAndLogin();
        using var body = new StringContent("not json", Encoding.UTF8, "application/json");

        // Act
        var response = await Client.PostAsync(ImportUrl, body);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }
}
