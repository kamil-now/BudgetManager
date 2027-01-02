using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using BudgetManager.Application.Models;
using BudgetManager.Domain;
using BudgetManager.Domain.Enums;
using BudgetManager.Domain.Models;

namespace BudgetManager.Application.Validators;

public static class ValidationExtensions
{
    private const int MinPasswordLength = 8;
    private const int MaxPasswordBytes = 72; // bcrypt ignores everything past 72 bytes
    private const int MaxSearchLength = 100;

    public static IEnumerable<T> EnsureNotLongerThan<T>(this IEnumerable<T> val, int max, [CallerArgumentExpression(nameof(val))] string? paramName = null)
    {
        if (val.Count() > max)
        {
            throw new ValidationException($"{paramName?.TrimName()} value is too long. Max length is {max}.");
        }
        return val;
    }

    public static int EnsureNonnegative(this int val, [CallerArgumentExpression(nameof(val))] string? paramName = null)
     => (int)EnsureNonnegative((decimal)val, paramName);

    public static decimal EnsureNonnegative(this decimal val, [CallerArgumentExpression(nameof(val))] string? paramName = null)
    {
        if (val < 0)
        {
            throw new ValidationException($"{paramName?.TrimName()} must be greater than or equal zero.");
        }
        return val;
    }

    public static decimal EnsurePositive(this decimal val, [CallerArgumentExpression(nameof(val))] string? paramName = null)
    {
        if (val <= 0)
        {
            throw new ValidationException($"{paramName?.TrimName()} must be greater than zero.");
        }
        return val;
    }

    public static IEnumerable<CreateFundDTO> EnsureValidFunds(this IEnumerable<CreateFundDTO> funds)
    {
        foreach (var fund in funds)
        {
            if (fund == null)
            {
                throw new ValidationException("Fund cannot be empty.");
            }

            fund.Name.EnsureNotEmpty("Fund name").EnsureNotLongerThan(Constants.MaxNameLength, "Fund name");
        }

        return funds;
    }

    public static IEnumerable<InitialFundAmountDTO> EnsureValidInitialFundAmounts(this IEnumerable<InitialFundAmountDTO>? amounts)
    {
        var array = amounts?.ToArray() ?? [];

        foreach (var allocation in array)
        {
            if (allocation == null)
            {
                throw new ValidationException("Initial allocation cannot be empty.");
            }

            var name = $"Initial allocation to {allocation.FundName}";
            if (allocation.Value == null)
            {
                throw new ValidationException($"{name} value cannot be empty.");
            }
            allocation.Value.EnsureValidMoney(name);
        }

        return array;
    }

    public static IEnumerable<AllocationStepDTO> EnsureValidAllocationSteps(this IEnumerable<AllocationStepDTO>? steps)
    {
        var array = steps?.ToArray() ?? [];
        foreach (var step in array)
        {
            if (step == null)
            {
                throw new ValidationException("Allocation step cannot be empty.");
            }
            step.FundId.EnsureNotEmpty("Allocation step fund");
            step.EnsureValidAllocationValue();
        }

        return array;
    }

    public static void EnsureValidPayouts(this IEnumerable<Payout> payouts)
    {
        payouts.EnsureNotLongerThan(Constants.MaxEarlierPayouts, "Earlier payouts");
        foreach (var payout in payouts)
        {
            if (payout == null)
            {
                throw new ValidationException("Payout cannot be empty.");
            }
            payout.Amount.EnsureValidAmount("Payout amount");
        }
    }

    public static void EnsureValidRange(this DateTimeOffset? from, DateTimeOffset? to)
    {
        if (from > to)
        {
            throw new ValidationException("From cannot be later than To.");
        }
    }

    public static void EnsureValid(this FeedItemFiltersDTO filters)
    {
        filters.From.EnsureValidRange(filters.To);
        filters.Search?.EnsureNotLongerThan(MaxSearchLength, nameof(filters.Search));
        foreach (var type in filters.Types ?? [])
        {
            if (!Enum.IsDefined(type))
            {
                throw new ValidationException($"Type '{type}' is not valid.");
            }
        }
    }

    private static void EnsureValidAllocationValue(this AllocationStepDTO step)
    {
        const string name = "Allocation step";
        var (_, sequence, type, value) = step;
        sequence.EnsureNonnegative($"{name} sequence");

        switch (type)
        {
            case AllocationStepType.Fixed:
                value?.EnsureValidAmount($"{name} amount");
                break;

            case AllocationStepType.Percent:
                value?.EnsureValidPercent($"{name} percent");
                break;

            case AllocationStepType.Remainder:
                break;

            default:
                throw new ValidationException($"{name} type '{type}' is not valid.");
        }
    }

    public static Guid EnsureNotEmpty(this Guid val, [CallerArgumentExpression(nameof(val))] string? paramName = null)
    {
        if (val == Guid.Empty)
        {
            throw new ValidationException($"{paramName?.TrimName()} cannot be empty.");
        }
        return val;
    }

    public static IEnumerable<T> EnsureNotEmpty<T>(this IEnumerable<T> val, [CallerArgumentExpression(nameof(val))] string? paramName = null)
    {
        if (val == null || !val.Any())
        {
            throw new ValidationException($"{paramName?.TrimName()} cannot be empty.");
        }
        return val;
    }

    public static Money EnsureValidMoney(this Money val, [CallerArgumentExpression(nameof(val))] string? paramName = null)
    {
        val.Currency.EnsureValidCurrency($"{paramName?.TrimName()} currency");
        val.Amount.EnsureValidAmount($"{paramName?.TrimName()} amount");

        return val;
    }

    public static decimal EnsureValidAmount(this decimal val, [CallerArgumentExpression(nameof(val))] string? paramName = null)
    {
        if (Math.Abs(val) > Constants.MaxMoneyAmount)
        {
            throw new ValidationException($"{paramName?.TrimName()} value '{val}' is too large. Max absolute value is {Constants.MaxMoneyAmount}.");
        }
        return val.EnsureNotMorePreciseThan(Constants.MoneyDecimalPlaces, paramName);
    }

    public static decimal EnsureNotMorePreciseThan(this decimal val, int decimalPlaces, [CallerArgumentExpression(nameof(val))] string? paramName = null)
    {
        if (decimal.Round(val, decimalPlaces) != val)
        {
            throw new ValidationException($"{paramName?.TrimName()} value '{val}' cannot have more than {decimalPlaces} decimal places.");
        }
        return val;
    }

    public static decimal EnsureValidPercent(this decimal val, [CallerArgumentExpression(nameof(val))] string? paramName = null)
        => val.EnsureNotMorePreciseThan(Constants.PercentDecimalPlaces, paramName);

    public static string EnsureValidCurrency(this string val, [CallerArgumentExpression(nameof(val))] string? paramName = null)
    {
        if (val == null || val.Length != Constants.CurrencyCodeLength || val.Any(x => !char.IsAsciiLetterUpper(x)))
        {
            throw new ValidationException($"{paramName?.TrimName()} value '{val}' is not a valid currency code.");
        }
        return val;
    }

    public static string EnsureOneOf(this string val, IReadOnlyList<string> allowed, [CallerArgumentExpression(nameof(val))] string? paramName = null)
    {
        if (val == null || !allowed.Contains(val))
        {
            throw new ValidationException($"{paramName?.TrimName()} value '{val}' is not valid. Allowed values are: {string.Join(", ", allowed)}.");
        }
        return val;
    }

    public static IEnumerable<string> EnsureValidFavoriteCurrencies(this IEnumerable<string>? currencies, [CallerArgumentExpression(nameof(currencies))] string? paramName = null)
    {
        if (currencies == null)
        {
            throw new ValidationException($"{paramName?.TrimName()} cannot be empty.");
        }

        var array = currencies.ToArray();
        foreach (var currency in array)
        {
            currency.EnsureValidCurrency($"{paramName?.TrimName()} currency");
        }
        return array;
    }

    public static void EnsureValidDashboard(this DashboardLayout? dashboard)
    {
        if (dashboard?.Columns is null)
        {
            throw new ValidationException("Dashboard cannot be empty.");
        }
        if (dashboard.Columns.Any(x => x?.Panels is null || x.Panels.Any(p => p is null)))
        {
            throw new ValidationException("Dashboard column must have panels.");
        }
    }

    public static void EnsureValidPreferences(this UserPreferencesDTO preferences)
    {
        preferences.Theme.EnsureOneOf(["system", "light", "dark"]);
        preferences.DateFormat.EnsureOneOf(["yyyy-MM-dd", "dd.MM.yyyy", "dd/MM/yyyy", "MM/dd/yyyy"]);
        preferences.DefaultCurrency.EnsureValidCurrency();
        preferences.FavoriteCurrencies.EnsureValidFavoriteCurrencies();
        preferences.Language.EnsureValidLanguage();
    }

    public static string EnsureValidLanguage(this string language, [CallerArgumentExpression(nameof(language))] string? paramName = null)
        => language.EnsureOneOf(["en", "pl"], paramName);

    public static string NormalizeEmail(this string email)
     => email.Trim().ToLowerInvariant();

    public static string EnsureValidEmail(this string val, [CallerArgumentExpression(nameof(val))] string? paramName = null)
    {
        val.EnsureNotEmpty(paramName).EnsureNotLongerThan(Constants.MaxEmailLength, paramName);
        if (!Regex.IsMatch(val, Constants.EmailRegexp))
        {
            throw new ValidationException($"{paramName?.TrimName()} value '{val}' is not a valid email address.");
        }
        return val;
    }

    public static string EnsureValidPassword(this string val, [CallerArgumentExpression(nameof(val))] string? paramName = null)
    {
        if (val == null || val.Length < MinPasswordLength)
        {
            throw new ValidationException($"{paramName?.TrimName()} must be at least {MinPasswordLength} characters long.");
        }
        if (Encoding.UTF8.GetByteCount(val) > MaxPasswordBytes)
        {
            throw new ValidationException($"{paramName?.TrimName()} is too long. Max length is {MaxPasswordBytes} bytes.");
        }
        return val;
    }

    private static string? TrimName(this string? paramName)
     => paramName == null || paramName.Any(char.IsWhiteSpace) ? paramName : paramName.Split('.').Last();
}
