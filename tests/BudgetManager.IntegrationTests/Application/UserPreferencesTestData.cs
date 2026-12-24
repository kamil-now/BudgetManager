using BudgetManager.Application.Models;
using BudgetManager.Domain;
using BudgetManager.Domain.Models;

namespace BudgetManager.IntegrationTests.Application;

public static class UserPreferencesTestData
{
    public static readonly DashboardLayout ThreeColumns = new(
    [
        new(50, [new("transactions", 100)]),
        new(30, [new("budgets", 100)]),
        new(20, [new("accounts", 100)])
    ]);

    public static readonly UserPreferencesDTO Valid = new("dark", "dd.MM.yyyy", "PLN", ["PLN", "EUR"], "pl", ThreeColumns);

    private static readonly DashboardColumn[] FirstTwoColumns = [ThreeColumns.Columns[0], ThreeColumns.Columns[1]];

    private const string PanelsError = "Dashboard must show each of the panels accounts, budgets, transactions once.";

    /// <summary>
    /// Refused by the validators with a ValidationException.
    /// </summary>
    public sealed class Invalid : TheoryData<UserPreferencesDTO, string>
    {
        public Invalid()
        {
            Add(Valid with { Theme = "blue" }, "Theme value 'blue' is not valid. Allowed values are: system, light, dark.");
            Add(Valid with { DateFormat = "yyyy/MM/dd" }, "DateFormat value 'yyyy/MM/dd' is not valid. Allowed values are: yyyy-MM-dd, dd.MM.yyyy, dd/MM/yyyy, MM/dd/yyyy.");
            Add(Valid with { DefaultCurrency = "eur" }, "DefaultCurrency value 'eur' is not a valid currency code.");
            Add(Valid with { FavoriteCurrencies = null! }, "FavoriteCurrencies cannot be empty.");
            Add(Valid with { FavoriteCurrencies = ["EUR", "US"] }, "FavoriteCurrencies currency value 'US' is not a valid currency code.");
            Add(Valid with { Language = "de" }, "Language value 'de' is not valid. Allowed values are: en, pl.");
            Add(Valid with { Dashboard = null! }, "Dashboard cannot be empty.");
            Add(Valid with { Dashboard = new([.. FirstTwoColumns, new(20, null!)]) }, "Dashboard column must have panels.");
        }
    }

    /// <summary>
    /// Refused by <see cref="UserPreferences"/> with a DomainException.
    /// </summary>
    public sealed class BreakingRules : TheoryData<UserPreferencesDTO, string>
    {
        public BreakingRules()
        {
            Add(Valid with { FavoriteCurrencies = ["EUR", "EUR"] }, "FavoriteCurrencies must be unique.");
            Add(Valid with { FavoriteCurrencies = ["AAA", "BBB", "CCC", "DDD", "EEE", "FFF", "GGG", "HHH", "III", "JJJ", "KKK"] },
                $"FavoriteCurrencies cannot have more than {Constants.MaxFavoriteCurrencies} entries.");
            Add(Valid with { Dashboard = new([]) }, "Dashboard must have between 1 and 3 columns.");
            Add(Valid with { Dashboard = new([.. ThreeColumns.Columns, new(10, [new("accounts", 100)])]) }, "Dashboard must have between 1 and 3 columns.");
            Add(Valid with { Dashboard = new([.. FirstTwoColumns, new(20, [])]) }, PanelsError);
            Add(Valid with { Dashboard = new([.. FirstTwoColumns, new(20, [new("budgets", 100)])]) }, PanelsError);
            Add(Valid with { Dashboard = new([.. FirstTwoColumns, new(20, [new("goals", 100)])]) }, PanelsError);
            Add(Valid with { Dashboard = new([.. FirstTwoColumns, new(20, [new("accounts", 50), new("accounts", 50)])]) }, PanelsError);
            Add(Valid with { Dashboard = new([.. FirstTwoColumns, new(25, [new("accounts", 100)])]) },
                "Dashboard column widths must each be at least 10 and add up to 100.");
            Add(Valid with { Dashboard = new([new(91, [new("transactions", 100)]), new(9, [new("accounts", 50), new("budgets", 50)])]) },
                "Dashboard column widths must each be at least 10 and add up to 100.");
            Add(Valid with { Dashboard = new([new(100, [new("transactions", 50), new("accounts", 45), new("budgets", 4)])]) },
                "Dashboard panel heights must each be at least 10 and add up to 100.");
        }
    }
}
