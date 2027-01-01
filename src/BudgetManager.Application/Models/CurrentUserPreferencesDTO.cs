using BudgetManager.Domain.Models;

namespace BudgetManager.Application.Models;

public record CurrentUserPreferencesDTO(
    string Theme,
    string DateFormat,
    string DefaultCurrency,
    IEnumerable<string> FavoriteCurrencies,
    string Language,
    IReadOnlyDictionary<Guid, DashboardLayout> Dashboards)
    : UserPreferencesDTO(Theme, DateFormat, DefaultCurrency, FavoriteCurrencies, Language);
