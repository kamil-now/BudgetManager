using System.Net;
using System.Net.Http.Json;
using BudgetManager.Application.Commands;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Api.Auth;

public class RegistrationAllowlistTests : BaseTest
{
    private readonly string _file = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.txt");
    private readonly string _email = $"test{Guid.NewGuid()}@email.com";
    private readonly HttpClient _client;

    public RegistrationAllowlistTests(ITestOutputHelper testOutputHelper, ApiFixture fixture) : base(testOutputHelper, fixture)
    {
        _client = fixture.CreateClient(builder => builder.UseSetting("Registration:AllowedEmailsFile", _file));
    }

    protected override void Dispose(bool disposing)
    {
        _client.Dispose();
        File.Delete(_file);
        base.Dispose(disposing);
    }

    [Fact]
    public async Task Register_WhenEmailIsListed_ShouldReturnOk()
    {
        // Arrange
        await File.WriteAllLinesAsync(_file, ["other@email.com", _email]);

        // Act
        var response = await Register();

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Register_WhenListedEmailDiffersInCaseAndWhitespace_ShouldReturnOk()
    {
        // Arrange
        await File.WriteAllTextAsync(_file, $" {_email.ToUpperInvariant()} \r\n");

        // Act
        var response = await Register();

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("")]
    [InlineData("other@email.com\n")]
    [InlineData("@email.com\n")]
    public async Task Register_WhenEmailIsNotListed_ShouldReturnUnprocessableEntity(string content)
    {
        // Arrange
        await File.WriteAllTextAsync(_file, content);

        // Act
        var response = await Register();

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Register_WhenFileIsMissing_ShouldReturnUnprocessableEntity()
    {
        // Act
        var response = await Register();

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Demo_WhenFileIsMissing_ShouldReturnOk()
    {
        // Act
        var response = await _client.PostAsync("/api/auth/demo", null);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Register_WhenEmailIsAddedWhileRunning_ShouldReturnOk()
    {
        // Arrange
        await File.WriteAllLinesAsync(_file, ["other@email.com"]);
        (await Register()).StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        await File.AppendAllLinesAsync(_file, [_email]);

        // Act
        var response = await Register();

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private Task<HttpResponseMessage> Register()
        => _client.PostAsJsonAsync("/api/auth/register", new CreateUserCommand(_email, "password", null));
}
