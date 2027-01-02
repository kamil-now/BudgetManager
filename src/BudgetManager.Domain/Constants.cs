namespace BudgetManager.Domain;

public static class Constants
{
    public const string EmailRegexp = @"^[^@\s]+@[^@\s]+\.[^@\s]+$";
    public const int CurrencyCodeLength = 3;
    public const int MoneyPrecision = 18;
    public const int MoneyDecimalPlaces = 2;
    public const int PercentDecimalPlaces = 2;
    public const decimal MaxMoneyAmount = 9_999_999_999_999_999.99m;
    public const int MaxNameLength = 100;
    public const int MaxEmailLength = 254;  // RFC 5321 limit
    public const int MaxTitleLength = 200;
    public const int MaxFavoriteCurrencies = 10;
    public const int MaxEarlierPayouts = 1000;
}
