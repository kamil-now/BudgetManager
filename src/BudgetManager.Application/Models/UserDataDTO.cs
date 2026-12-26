namespace BudgetManager.Application.Models;

public sealed record UserDataDTO(UserDataDTO.PreferencesData Preferences, IReadOnlyList<UserDataDTO.LedgerData> Ledgers)
{
    public sealed record PreferencesData(string Theme, string DateFormat, string DefaultCurrency, IReadOnlyList<string> FavoriteCurrencies, string Language, DashboardData Dashboard);
    public sealed record DashboardData(IReadOnlyList<DashboardColumnData> Columns);
    public sealed record DashboardColumnData(int Width, IReadOnlyList<DashboardPanelData> Panels);
    public sealed record DashboardPanelData(string Name, int Height);

    public sealed record LedgerData(
        string Name,
        IReadOnlyList<AccountData> Accounts,
        IReadOnlyList<BudgetData> Budgets,
        IReadOnlyList<TransferData> Transfers,
        IReadOnlyList<ExchangeData> Exchanges,
        IReadOnlyList<InitialAllocationData> InitialAllocations,
        IReadOnlyList<AllocationData> Allocations,
        IReadOnlyList<AllocationTemplateData> AllocationTemplates);

    public sealed record AccountData(int Id, string Name, bool Archived, InitialBalanceData? InitialBalance, IReadOnlyList<IncomeData> Incomes, IReadOnlyList<ExpenseData> Expenses);
    public sealed record InitialBalanceData(decimal Amount, string Currency, string? Title, DateTimeOffset CreatedAt);
    public sealed record IncomeData(decimal Amount, string Currency, DateTimeOffset Date, string? Title, DateTimeOffset CreatedAt, IncomeAllocationData? Allocation);
    public sealed record IncomeAllocationData(IReadOnlyList<StepData> Steps, IReadOnlyList<FundAmountData> Amounts);
    public sealed record ExpenseData(decimal Amount, string Currency, DateTimeOffset Date, string? Title, DateTimeOffset CreatedAt, int? Fund);
    public sealed record BudgetData(string Name, IReadOnlyList<FundData> Funds);
    public sealed record FundData(int Id, string Name, bool Archived);
    public sealed record MoneyData(decimal Amount, string Currency);
    public sealed record TransferData(int From, int To, decimal Amount, string Currency, DateTimeOffset Date, string? Title, DateTimeOffset CreatedAt);
    public sealed record ExchangeData(int From, int To, MoneyData Sold, MoneyData Bought, DateTimeOffset Date, string? Title, DateTimeOffset CreatedAt);
    public sealed record InitialAllocationData(string Currency, string? Title, DateTimeOffset CreatedAt, IReadOnlyList<StepData> Steps, IReadOnlyList<FundAmountData> Amounts);
    public sealed record AllocationData(DateTimeOffset Date, string Currency, string? Title, DateTimeOffset CreatedAt, IReadOnlyList<StepData> Steps, IReadOnlyList<FundAmountData> Amounts);
    public sealed record AllocationTemplateData(string Name, IReadOnlyList<StepData> Steps);
    public sealed record FundAmountData(int Fund, decimal Amount);

    public sealed record StepData(int Fund, StepType Type, decimal? Value);

    public enum StepType
    {
        Fixed,
        Percent,
        Remainder
    }
}
