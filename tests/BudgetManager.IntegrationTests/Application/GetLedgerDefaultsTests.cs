using BudgetManager.Application.Commands;
using BudgetManager.Application.Queries;
using BudgetManager.Domain.Models;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class GetLedgerDefaultsTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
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
    public async Task GetLedgerDefaults_WhenFileIsShipped_ShouldReturnNameBudgetAndAccount(string language)
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        await SetLanguageAsync(language);

        // Act
        var result = await Mediator.Send(new GetLedgerDefaultsQuery());

        // Assert
        result.ShouldSatisfyAllConditions(
            x => x.Name.ShouldNotBeNullOrWhiteSpace(),
            x => x.Budgets.ShouldNotBeEmpty(),
            x => x.Accounts.ShouldNotBeEmpty());
    }

    [Theory]
    [InlineData("en", "English ledger", "English budget", "English fund", "English account")]
    [InlineData("pl", "Polish ledger", "Polish budget", "Polish fund", "Polish account")]
    public async Task GetLedgerDefaults_WhenUserHasLanguage_ShouldReturnContentOfThatLanguage(
        string language, string ledger, string budget, string fund, string account)
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        await File.WriteAllTextAsync(FilePath(_fixture, "en"), Content("English ledger", "English budget", "English fund", "English account"));
        await File.WriteAllTextAsync(FilePath(_fixture, "pl"), Content("Polish ledger", "Polish budget", "Polish fund", "Polish account"));
        await SetLanguageAsync(language);

        // Act
        var result = await Mediator.Send(new GetLedgerDefaultsQuery());

        // Assert
        result.ShouldSatisfyAllConditions(
            x => x.Name.ShouldBe(ledger),
            x => x.Budgets.Select(b => b.Name).ShouldBe([budget]),
            x => x.Budgets.Single().Funds.ShouldBe([fund]),
            x => x.Accounts.ShouldBe([account]));
    }

    [Fact]
    public async Task GetLedgerDefaults_WhenFileWasEdited_ShouldReturnNewContentWithoutRestart()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        await File.WriteAllTextAsync(_file, Content("First", "Budget", "Fund", "Account"));
        (await Mediator.Send(new GetLedgerDefaultsQuery())).Name.ShouldBe("First");
        await File.WriteAllTextAsync(_file, Content("Second", "Budget", "Fund", "Account"));

        // Act
        var result = await Mediator.Send(new GetLedgerDefaultsQuery());

        // Assert
        result.Name.ShouldBe("Second");
    }

    [Fact]
    public async Task GetLedgerDefaults_WhenFileHasCommentsAndTrailingCommas_ShouldReturnItsContent()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        await File.WriteAllTextAsync(_file, """
            // edited by hand
            { "name": "Edited", "budgets": [], "accounts": ["Wallet",], }
            """);

        // Act
        var result = await Mediator.Send(new GetLedgerDefaultsQuery());

        // Assert
        result.Accounts.ShouldBe(["Wallet"]);
    }

    [Theory]
    [InlineData("""{ "name": "Edited", "budgets": [] }""", "$")]
    [InlineData("""{ "name": "Edited", "budgets": [], "accounts": [], "extra": 1 }""", "$.extra")]
    [InlineData("""{ "name": null, "budgets": [], "accounts": [] }""", "$.name")]
    [InlineData("""{ "name": "Edited", "budgets": [{ "name": "B", "funds": [1] }], "accounts": [] }""", "$.budgets[0].funds[0]")]
    [InlineData("""{ "name": "Edited", "budgets": [], "accounts": ["Cash", null] }""", "$.accounts")]
    [InlineData("""{ "name": "Edited", "budgets": [null], "accounts": [] }""", "$.budgets")]
    public async Task GetLedgerDefaults_WhenFileIsInvalid_ShouldThrow_And_NameFileAndJsonPath(string content, string jsonPath)
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        await File.WriteAllTextAsync(_file, content);

        // Act & Assert
        var ex = await Should.ThrowAsync<InvalidOperationException>(() => Mediator.Send(new GetLedgerDefaultsQuery()));
        ex.Message.ShouldContain(_file);
        ex.Message.ShouldContain(jsonPath);
    }

    [Fact]
    public async Task GetLedgerDefaults_WhenFileIsMissing_ShouldThrow_And_NameFile()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        File.Delete(_file);

        // Act & Assert
        var ex = await Should.ThrowAsync<InvalidOperationException>(() => Mediator.Send(new GetLedgerDefaultsQuery()));
        ex.Message.ShouldContain(_file);
    }

    private static string FilePath(ApplicationFixture fixture, string language) => Path.Combine(fixture.PresetsPath, $"new-ledger.{language}.json");

    private static string Content(string ledger, string budget, string fund, string account)
        => $$"""{ "name": "{{ledger}}", "budgets": [{ "name": "{{budget}}", "funds": ["{{fund}}"] }], "accounts": ["{{account}}"] }""";

    private Task SetLanguageAsync(string language)
        => Mediator.Send(new UpdateUserPreferencesCommand("light", "yyyy-MM-dd", "PLN", ["PLN"], language, DashboardLayout.Default));
}
