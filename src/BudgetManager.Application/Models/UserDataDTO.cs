namespace BudgetManager.Application.Models;

public sealed record UserDataDTO(UserDataDTO.PreferencesData Preferences, IReadOnlyList<UserDataDTO.BudgetData> Budgets)
{
    public sealed record PreferencesData(string Theme, string DateFormat, string DefaultCurrency, IReadOnlyList<string> FavoriteCurrencies, string Language, IReadOnlyList<DashboardData> Dashboards);

    /// <summary>
    /// <paramref name="Budget"/> is the id of a budget of the file.
    /// </summary>
    public sealed record DashboardData(int Budget, IReadOnlyList<DashboardColumnData> Columns);
    public sealed record DashboardColumnData(int Width, IReadOnlyList<DashboardPanelData> Panels);

    /// <summary>
    /// <paramref name="Account"/> is the id of an account of the dashboard's budget.
    /// </summary>
    public sealed record DashboardPanelData(string Name, int Height, int? Account = null);

    /// <summary>
    /// <paramref name="Id"/> is local to the file; <paramref name="Successor"/> is the id of the budget that continues this one.
    /// </summary>
    public sealed record BudgetData(
        int Id,
        int? Successor,
        string Name,
        IReadOnlyList<AccountData> Accounts,
        IReadOnlyList<FundData> Funds,
        IReadOnlyList<TransferData> Transfers,
        IReadOnlyList<ExchangeData> Exchanges,
        IReadOnlyList<InitialAllocationData> InitialAllocations,
        IReadOnlyList<AllocationData> Allocations,
        IReadOnlyList<AllocationTemplateData> AllocationTemplates,
        IReadOnlyList<PositionData>? Positions = null);

    public sealed record AccountData(int Id, string Name, bool Archived, IReadOnlyList<InitialBalanceData> InitialBalances, IReadOnlyList<IncomeData> Incomes, IReadOnlyList<ExpenseData> Expenses, bool InvestmentAccount = false);
    public sealed record InitialBalanceData(decimal Amount, string Currency, string? Title, DateTimeOffset CreatedAt);
    public sealed record IncomeData(decimal Amount, string Currency, DateTimeOffset Date, string? Title, DateTimeOffset CreatedAt, IncomeAllocationData? Allocation, int? Position = null);
    public sealed record IncomeAllocationData(IReadOnlyList<StepData> Steps, IReadOnlyList<FundAmountData> Amounts);
    public sealed record ExpenseData(decimal Amount, string Currency, DateTimeOffset Date, string? Title, DateTimeOffset CreatedAt, int? Fund);
    public sealed record FundData(int Id, string Name, bool Archived);
    public sealed record MoneyData(decimal Amount, string Currency);
    public sealed record TransferData(int From, int To, decimal Amount, string Currency, DateTimeOffset Date, string? Title, DateTimeOffset CreatedAt);
    public sealed record ExchangeData(int From, int To, MoneyData Sold, MoneyData Bought, DateTimeOffset Date, string? Title, DateTimeOffset CreatedAt);
    public sealed record InitialAllocationData(string Currency, string? Title, DateTimeOffset CreatedAt, IReadOnlyList<StepData> Steps, IReadOnlyList<FundAmountData> Amounts);
    public sealed record AllocationData(DateTimeOffset Date, string Currency, string? Title, DateTimeOffset CreatedAt, IReadOnlyList<StepData> Steps, IReadOnlyList<FundAmountData> Amounts);
    public sealed record AllocationTemplateData(string Name, IReadOnlyList<StepData> Steps);
    public sealed record FundAmountData(int Fund, decimal Amount);

    /// <summary>
    /// A closed position has its closing value and date in <paramref name="Value"/> and <paramref name="ValueDate"/>. Its result is not among the incomes and expenses.
    /// </summary>
    public sealed record PositionData(
        int Id,
        int Account,
        int Fund,
        string Name,
        DateTimeOffset OpenedOn,
        decimal OpeningValue,
        string Currency,
        decimal? Value,
        DateTimeOffset? ValueDate,
        bool Closed,
        decimal? TaxPercent,
        DateTimeOffset CreatedAt,
        DateTimeOffset? ResultCreatedAt,
        IReadOnlyList<PayoutData> EarlierPayouts);
    public sealed record PayoutData(DateTimeOffset Date, decimal Amount);

    public sealed record StepData(int Fund, StepType Type, decimal? Value);

    public enum StepType
    {
        Fixed,
        Percent,
        Remainder
    }
}
