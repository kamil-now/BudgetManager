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
    public DashboardLayout Dashboard { get; private set; } = DashboardLayout.Default;

    public static UserPreferences Create(string theme, string dateFormat, string defaultCurrency, IEnumerable<string> favoriteCurrencies, string language, DashboardLayout dashboard)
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
        dashboard.EnsureValid();

        return new UserPreferences
        {
            Theme = theme,
            DateFormat = dateFormat,
            DefaultCurrency = defaultCurrency,
            FavoriteCurrencies = favorites,
            Language = language,
            Dashboard = dashboard
        };
    }
}
