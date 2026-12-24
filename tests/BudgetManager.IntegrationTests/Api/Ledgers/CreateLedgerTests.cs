using System.Net;
using System.Net.Http.Json;
using BudgetManager.Application.Commands;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Api.Ledgers;

public class LedgersControllerTests(ITestOutputHelper testOutputHelper, ApiFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private const string _baseUrl = "/api/ledgers";

    internal static CreateLedgerCommand ValidCommand = new(
        "[ledger name]",
        [
          new(
            "[budget name]",
            [
              new("[fund name]")
            ])
        ],
        [
          new(new(123, "EUR"), "[account name]")
        ],
        [
          new("[budget name]", "[fund name]", new(123, "EUR"))
        ]);

    [Fact]
    public async Task CreateLedger_WhenRequestIsValid_201()
    {
        // Arrange
        await RegisterAndLogin();

        // Act
        var response = await Client.PostAsJsonAsync(_baseUrl, ValidCommand);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Fact]
    public async Task CreateLedger_WhenRequestIsInvalid_400()
    {
        // Arrange
        await RegisterAndLogin();

        // Act
        var response = await Client.PostAsJsonAsync(_baseUrl, new { });

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }
}
