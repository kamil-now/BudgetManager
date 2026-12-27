using System.Globalization;
using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Mappers;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class DemoUsersPresetTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private const int MaxDaysSinceNewestTransaction = 7;

    [Theory]
    [InlineData("en", "2026-03-01")]
    [InlineData("en", "2026-03-15")]
    [InlineData("en", "2026-03-28")]
    [InlineData("en", "2026-03-31")]
    [InlineData("en", "2026-02-28")]
    [InlineData("pl", "2026-03-01")]
    [InlineData("pl", "2026-03-15")]
    [InlineData("pl", "2026-03-28")]
    [InlineData("pl", "2026-03-31")]
    [InlineData("pl", "2026-02-28")]
    public async Task Build_WhenFileIsShipped_ShouldBuildEveryUser_And_KeepTransactionsRecent_And_KeepAccountsAboveZero(string language, string startDate)
    {
        // Arrange
        var presets = _fixture.GetService<IPresets>(_testOutputHelper)!;
        var preset = await presets.ReadDemoUsersAsync(language, default);
        var now = DateTimeOffset.Parse(startDate + "T10:30:00Z", CultureInfo.InvariantCulture);

        // Act
        var result = DemoBuilder.Build(preset, language, now, now.AddHours(24), "hash");

        // Assert
        result.Users.Count().ShouldBe(preset.Users.Count());
        foreach (var user in result.Users)
        {
            var accounts = user.Ledgers.SelectMany(x => x.Accounts).ToArray();
            var daysSinceNewest = (now.Date - accounts.SelectMany(x => x.Transactions).Where(x => !x.IsInitial).Max(x => x.Date).Date).Days;
            var accountsBelowZero = accounts.Where(x => x.Transactions.Sum(t => t.Value.Amount) < 0).Select(x => x.Name);

            user.ShouldSatisfyAllConditions(
                () => daysSinceNewest.ShouldBeLessThanOrEqualTo(MaxDaysSinceNewestTransaction),
                () => accountsBelowZero.ShouldBeEmpty());
        }
    }
}
