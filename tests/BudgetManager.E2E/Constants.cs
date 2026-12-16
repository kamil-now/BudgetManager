namespace BudgetManager.E2E;

public static class Constants
{
    public const string BaseUrl = "http://localhost:4300";
    public const string Password = "Password123!";
    public const string LedgerIdKey = "budget-manager.ledgerId";
    public const string PreferencesKey = "budget-manager.preferences";
    public const string SessionCookieName = "budget-manager.session";
    public const float ExpectTimeout = 10_000;
    public const float ActionTimeout = 15_000;
    public const float NavigationTimeout = 20_000;
    public static readonly string TracesFolder = Path.Combine(AppContext.BaseDirectory, "traces");
}
