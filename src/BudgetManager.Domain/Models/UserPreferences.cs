namespace BudgetManager.Domain.Models;

public sealed class UserPreferences
{
    private const string DefaultTheme = "system";
    private const string DefaultDateFormat = "yyyy-MM-dd";
    private const string DefaultCurrencyCode = "EUR";
    private const string DefaultLanguage = "en";
    private static readonly string[] DefaultFavoriteCurrencies = ["EUR", "USD", "PLN"];

    public string Theme { get; private set; } = DefaultTheme;
    public string DateFormat { get; private set; } = DefaultDateFormat;
    public string DefaultCurrency { get; private set; } = DefaultCurrencyCode;
    public List<string> FavoriteCurrencies { get; private set; } = [.. DefaultFavoriteCurrencies];
    public string Language { get; private set; } = DefaultLanguage;
    public IReadOnlyDictionary<Guid, DashboardLayout> Dashboards { get; private set; } = new Dictionary<Guid, DashboardLayout>();

    public static UserPreferences Create(string theme, string dateFormat, string defaultCurrency, IEnumerable<string> favoriteCurrencies, string language)
    {
        var preferences = new UserPreferences();
        preferences.Update(theme, dateFormat, defaultCurrency, favoriteCurrencies, language);
        return preferences;
    }

    public void Update(string theme, string dateFormat, string defaultCurrency, IEnumerable<string> favoriteCurrencies, string language)
    {
        var favorites = favoriteCurrencies.ToList();
        if (favorites.Count > Constants.MaxFavoriteCurrencies)
        {
            throw new DomainException($"FavoriteCurrencies cannot have more than {Constants.MaxFavoriteCurrencies} entries.");
        }
        if (favorites.Distinct().Count() != favorites.Count)
        {
            throw new DomainException("FavoriteCurrencies must be unique.");
        }

        Theme = theme;
        DateFormat = dateFormat;
        DefaultCurrency = defaultCurrency;
        FavoriteCurrencies = favorites;
        Language = language;
    }

    public void SetDashboard(Guid budgetId, DashboardLayout dashboard)
    {
        dashboard.EnsureValid();
        Dashboards = new Dictionary<Guid, DashboardLayout>(Dashboards) { [budgetId] = dashboard };
    }

    public void RemoveDashboard(Guid budgetId)
        => Dashboards = Dashboards.Where(x => x.Key != budgetId).ToDictionary();

    public void CopyDashboard(Guid fromBudgetId, Guid toBudgetId, IReadOnlyDictionary<Guid, Guid> accountIds)
    {
        if (Dashboards.TryGetValue(fromBudgetId, out var dashboard))
        {
            SetDashboard(toBudgetId, dashboard.ContinueWith(accountIds));
        }
    }
}
