using BudgetManager.Application.Commands;
using BudgetManager.Application.Queries;
using BudgetManager.Domain.Models;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class GetBudgetDefaultsTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private readonly Dictionary<string, string> _originals = new[] { "en", "pl" }.ToDictionary(x => x, x => File.ReadAllText(FilePath(fixture, x)));
    private readonly string _file = FilePath(fixture, "en");

    protected override void Dispose(bool disposing)
    {
        foreach (var (language, content) in _originals)
        {
            File.WriteAllText(FilePath(_fixture, language), content);
        }
        base.Dispose(disposing);
    }

    [Theory]
    [InlineData("en")]
    [InlineData("pl")]
    public async Task GetBudgetDefaults_WhenFileIsShipped_ShouldReturnNameFundsAndAccount(string language)
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        await SetLanguageAsync(language);

        // Act
        var result = await Mediator.Send(new GetBudgetDefaultsQuery());

        // Assert
        result.ShouldSatisfyAllConditions(
            x => x.Name.ShouldNotBeNullOrWhiteSpace(),
            x => x.Funds.ShouldNotBeEmpty(),
            x => x.Accounts.ShouldNotBeEmpty());
    }

    [Theory]
    [InlineData("en", "English budget", "English fund", "English account")]
    [InlineData("pl", "Polish budget", "Polish fund", "Polish account")]
    public async Task GetBudgetDefaults_WhenUserHasLanguage_ShouldReturnContentOfThatLanguage(
        string language, string budget, string fund, string account)
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        await File.WriteAllTextAsync(FilePath(_fixture, "en"), Content("English budget", "English fund", "English account"));
        await File.WriteAllTextAsync(FilePath(_fixture, "pl"), Content("Polish budget", "Polish fund", "Polish account"));
        await SetLanguageAsync(language);

        // Act
        var result = await Mediator.Send(new GetBudgetDefaultsQuery());

        // Assert
        result.ShouldSatisfyAllConditions(
            x => x.Name.ShouldBe(budget),
            x => x.Funds.ShouldBe([fund]),
            x => x.Accounts.ShouldBe([account]));
    }

    [Fact]
    public async Task GetBudgetDefaults_WhenFileWasEdited_ShouldReturnNewContentWithoutRestart()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        await File.WriteAllTextAsync(_file, Content("First", "Fund", "Account"));
        (await Mediator.Send(new GetBudgetDefaultsQuery())).Name.ShouldBe("First");
        await File.WriteAllTextAsync(_file, Content("Second", "Fund", "Account"));

        // Act
        var result = await Mediator.Send(new GetBudgetDefaultsQuery());

        // Assert
        result.Name.ShouldBe("Second");
    }

    [Fact]
    public async Task GetBudgetDefaults_WhenFileHasCommentsAndTrailingCommas_ShouldReturnItsContent()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        await File.WriteAllTextAsync(_file, """
            // edited by hand
            { "name": "Edited", "funds": [], "accounts": ["Wallet",], }
            """);

        // Act
        var result = await Mediator.Send(new GetBudgetDefaultsQuery());

        // Assert
        result.Accounts.ShouldBe(["Wallet"]);
    }

    [Theory]
    [InlineData("""{ "name": "Edited", "funds": [] }""", "$")]
    [InlineData("""{ "name": "Edited", "funds": [], "accounts": [], "extra": 1 }""", "$.extra")]
    [InlineData("""{ "name": null, "funds": [], "accounts": [] }""", "$.name")]
    [InlineData("""{ "name": "Edited", "funds": [1], "accounts": [] }""", "$.funds[0]")]
    [InlineData("""{ "name": "Edited", "funds": [], "accounts": ["Cash", null] }""", "$.accounts")]
    [InlineData("""{ "name": "Edited", "funds": [null], "accounts": [] }""", "$.funds")]
    public async Task GetBudgetDefaults_WhenFileIsInvalid_ShouldThrow_And_NameFileAndJsonPath(string content, string jsonPath)
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        await File.WriteAllTextAsync(_file, content);

        // Act & Assert
        var ex = await Should.ThrowAsync<InvalidOperationException>(() => Mediator.Send(new GetBudgetDefaultsQuery()));
        ex.Message.ShouldContain(_file);
        ex.Message.ShouldContain(jsonPath);
    }

    [Fact]
    public async Task GetBudgetDefaults_WhenFileIsMissing_ShouldThrow_And_NameFile()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        File.Delete(_file);

        // Act & Assert
        var ex = await Should.ThrowAsync<InvalidOperationException>(() => Mediator.Send(new GetBudgetDefaultsQuery()));
        ex.Message.ShouldContain(_file);
    }

    private static string FilePath(ApplicationFixture fixture, string language) => Path.Combine(fixture.PresetsPath, $"new-budget.{language}.json");

    private static string Content(string budget, string fund, string account)
        => $$"""{ "name": "{{budget}}", "funds": ["{{fund}}"], "accounts": ["{{account}}"] }""";

    private Task SetLanguageAsync(string language)
        => Mediator.Send(new UpdateUserPreferencesCommand("light", "yyyy-MM-dd", "PLN", ["PLN"], language, DashboardLayout.Default));
}
