using BudgetManager.Domain.Models;

namespace BudgetManager.Application.Models;

public record UserPreferencesDTO(
    string Theme,
    string DateFormat,
    string DefaultCurrency,
    IEnumerable<string> FavoriteCurrencies,
    string Language,
    DashboardLayout Dashboard)
{
    public UserPreferences ToPreferences()
        => UserPreferences.Create(Theme, DateFormat, DefaultCurrency, FavoriteCurrencies, Language, Dashboard);
}
