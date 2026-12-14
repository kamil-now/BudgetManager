using System.Globalization;

namespace BudgetManager.E2E;

public static class TestData
{
    public static string UniqueEmail(string prefix = "e2e") => $"{prefix}+{Guid.NewGuid():N}@example.com";

    public static string Day(int daysAgo = 0) => DateTime.Today.AddDays(-daysAgo).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static string Midnight(int daysAgo = 0) => $"{Day(daysAgo)}T00:00:00.000Z";

    public static string Weekday(int daysAgo = 0) => DateTime.Today.AddDays(-daysAgo).ToString("ddd", CultureInfo.GetCultureInfo("en-US"));
}
