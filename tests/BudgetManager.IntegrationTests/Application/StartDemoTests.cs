using BudgetManager.Application.Commands;
using BudgetManager.Application.Validators;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class StartDemoTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private const string FileName = "demo-users.en.json";
    private static readonly TimeSpan DemoLifetime = TimeSpan.FromHours(24);
    private static readonly TimeSpan DatabasePrecision = TimeSpan.FromMilliseconds(1);

    private readonly string _file = Path.Combine(fixture.PresetsPath, FileName);
    private readonly string _original = File.ReadAllText(Path.Combine(fixture.PresetsPath, FileName));

    protected override void Dispose(bool disposing)
    {
        File.WriteAllText(_file, _original);
        base.Dispose(disposing);
    }

    [Fact]
    public async Task StartDemo_WhenLanguageIsValid_ShouldCreateEveryUserOfTheFile()
    {
        // Arrange
        await WriteFileAsync(ValidUser("First"), ValidUser("Second"));
        MockUnauthenticatedUser();

        // Act
        var session = await Mediator.Send(new StartDemoCommand("en"));

        // Assert
        var userIds = await DemoUserIdsAsync(session.UserId);
        var users = await DbContext.Users.AsNoTracking().Where(x => userIds.Contains(x.Id)).Include(x => x.Ledgers).ToListAsync();
        userIds.Select(id => users.Single(x => x.Id == id).Name).ShouldBe(["First", "Second"]);
        users.ShouldAllBe(x => x.Ledgers.Count == 1 && x.Email.EndsWith("@demo.invalid"));
        (await DbContext.DemoUsers.AsNoTracking().Where(x => userIds.Contains(x.UserId)).OrderBy(x => x.Sequence).Select(x => x.Description).ToArrayAsync())
            .ShouldBe(["First description", "Second description"]);
    }

    [Fact]
    public async Task StartDemo_WhenLanguageIsValid_ShouldOpenSessionOfFirstUserUntilEndOfDemo()
    {
        // Arrange
        await WriteFileAsync(ValidUser("First"), ValidUser("Second"));
        MockUnauthenticatedUser();
        var before = DateTimeOffset.UtcNow;

        // Act
        var session = await Mediator.Send(new StartDemoCommand("en"));

        // Assert
        var userIds = await DemoUserIdsAsync(session.UserId);
        var stored = await DbContext.Sessions.AsNoTracking().SingleAsync(x => x.UserId == session.UserId);
        var demo = await DbContext.DemoUsers.AsNoTracking().SingleAsync(x => x.UserId == session.UserId);
        session.UserId.ShouldBe(userIds[0]);
        session.User.Name.ShouldBe("First");
        stored.ExpiresAt.ShouldBe(session.ExpiresAt, DatabasePrecision);
        demo.ExpiresAt.ShouldBe(session.ExpiresAt, DatabasePrecision);
        session.ExpiresAt.ShouldBeInRange(before + DemoLifetime, DateTimeOffset.UtcNow + DemoLifetime);
    }

    [Fact]
    public async Task StartDemo_WhenLanguageIsUnknown_ShouldThrowValidationException()
    {
        // Arrange
        MockUnauthenticatedUser();

        // Act & Assert
        await Should.ThrowAsync<ValidationException>(() => Mediator.Send(new StartDemoCommand("xx")));
    }

    [Fact]
    public async Task StartDemo_WhenFileCannotBeBuilt_ShouldCreateNothing()
    {
        // Arrange
        await WriteFileAsync(ValidUser("First"), ValidUser("Second", expenseAccount: "Missing"));
        MockUnauthenticatedUser();
        var usersBefore = await DbContext.Users.CountAsync();

        // Act & Assert
        await Should.ThrowAsync<InvalidOperationException>(() => Mediator.Send(new StartDemoCommand("en")));
        (await DbContext.Users.CountAsync()).ShouldBe(usersBefore);
    }

    private Task WriteFileAsync(params string[] users)
        => File.WriteAllTextAsync(
            _file,
            $$"""{ "currency": "EUR", "favoriteCurrencies": ["EUR"], "dateFormat": "yyyy-MM-dd", "months": 2, "users": [{{string.Join(",", users)}}] }""");

    private static string ValidUser(string title, string expenseAccount = "Cash") => $$"""
        {
          "title": "{{title}}",
          "description": "{{title}} description",
          "ledgers": [{
            "name": "Home",
            "accounts": [{ "name": "Cash", "balance": 100 }],
            "budgets": [{ "name": "Budget", "funds": [{ "name": "Food", "balance": 100 }] }],
            "expenses": [{ "day": 1, "title": "Lunch", "amount": 5, "account": "{{expenseAccount}}", "fund": "Food" }]
          }]
        }
        """;
}
