using BudgetManager.Application.Models;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Enums;
using BudgetManager.Domain.Interfaces;
using BudgetManager.Domain.Models;
using static BudgetManager.Application.Models.UserDataDTO;

namespace BudgetManager.Application.Mappers;

internal static class UserDataExportMapper
{
    private const int FormatVersion = 1;

    public static UserDataFileDTO ToFile(string? name, string email, UserData data)
    {
        var transfersByLedger = data.Transfers.ToLookup(x => x.Expense.Account.LedgerId);
        var allocationsByLedger = data.Allocations.ToLookup(x => x.LedgerId);

        return new UserDataFileDTO(
            FormatVersion,
            DateTimeOffset.UtcNow,
            new UserDataFileDTO.UserInfo(name, email),
            new UserDataDTO(
                ToPreferencesData(data.Preferences),
                [.. data.Ledgers.Select(x => ToLedger(x, transfersByLedger[x.Id], allocationsByLedger[x.Id]))]));
    }

    private static PreferencesData ToPreferencesData(UserPreferences preferences)
        => new(
            preferences.Theme,
            preferences.DateFormat,
            preferences.DefaultCurrency,
            [.. preferences.FavoriteCurrencies],
            preferences.Language,
            new DashboardData([.. preferences.Dashboard.Columns.Select(c => new DashboardColumnData(c.Width, [.. c.Panels.Select(p => new DashboardPanelData(p.Name, p.Height))]))]));

    private static LedgerData ToLedger(Ledger ledger, IEnumerable<AccountTransfer> transfers, IEnumerable<Allocation> allocations)
    {
        var accountNumbers = Number(ledger.Accounts.Select(x => x.Id));
        var fundNumbers = Number(ledger.Budgets.SelectMany(x => x.Funds).Select(x => x.Id));
        var transferTransactionIds = transfers.SelectMany(x => new[] { x.IncomeId, x.ExpenseId }).ToHashSet();
        var allocationsByIncome = allocations.Where(x => x.IncomeId is not null).ToDictionary(x => x.IncomeId!.Value);

        return new LedgerData(
            ledger.Name,
            [.. ledger.Accounts.Select(x => ToAccount(x, accountNumbers[x.Id], transferTransactionIds, allocationsByIncome, fundNumbers))],
            [.. ledger.Budgets.Select(x => new BudgetData(x.Name, [.. x.Funds.Select(f => new FundData(fundNumbers[f.Id], f.Name, f.IsArchived))]))],
            [.. transfers.Where(x => !x.IsExchange).Select(x => ToTransfer(x, accountNumbers))],
            [.. transfers.Where(x => x.IsExchange).Select(x => ToExchange(x, accountNumbers))],
            [.. allocations.Where(x => x.IsInitial).Select(x => new InitialAllocationData(x.Currency, x.Title, x.CreatedAt, ToSteps(x.Steps, fundNumbers), ToAmounts(x, fundNumbers)))],
            [.. allocations.Where(x => x is { IsInitial: false, IncomeId: null }).Select(x => new AllocationData(x.Date, x.Currency, x.Title, x.CreatedAt, ToSteps(x.Steps, fundNumbers), ToAmounts(x, fundNumbers)))],
            [.. ledger.AllocationTemplates.Select(x => new AllocationTemplateData(x.Name, ToSteps(x.Steps, fundNumbers)))]);
    }

    private static AccountData ToAccount(
        Account account,
        int number,
        HashSet<Guid> transferTransactionIds,
        Dictionary<Guid, Allocation> allocationsByIncome,
        Dictionary<Guid, int> fundNumbers)
    {
        var initial = account.Transactions.SingleOrDefault(x => x.IsInitial);
        var transactions = account.Transactions.Where(x => !x.IsInitial && !transferTransactionIds.Contains(x.Id)).ToArray();

        return new AccountData(
            number,
            account.Name,
            account.IsArchived,
            initial is null ? null : new InitialBalanceData(initial.Value.Amount, initial.Value.Currency, initial.Title, initial.CreatedAt),
            [.. transactions.Where(x => x.Value.Amount > 0).Select(x => new IncomeData(
                x.Value.Amount,
                x.Value.Currency,
                x.Date,
                x.Title,
                x.CreatedAt,
                allocationsByIncome.TryGetValue(x.Id, out var allocation) ? new IncomeAllocationData(ToSteps(allocation.Steps, fundNumbers), ToAmounts(allocation, fundNumbers)) : null))],
            [.. transactions.Where(x => x.Value.Amount < 0).Select(x => new ExpenseData(
                -x.Value.Amount,
                x.Value.Currency,
                x.Date,
                x.Title,
                x.CreatedAt,
                x.FundId is { } fundId ? fundNumbers[fundId] : null))]);
    }

    private static TransferData ToTransfer(AccountTransfer transfer, Dictionary<Guid, int> accountNumbers)
        => new(
            accountNumbers[transfer.Expense.AccountId],
            accountNumbers[transfer.Income.AccountId],
            transfer.Income.Value.Amount,
            transfer.Income.Value.Currency,
            transfer.Income.Date,
            transfer.Income.Title,
            transfer.CreatedAt);

    private static ExchangeData ToExchange(AccountTransfer transfer, Dictionary<Guid, int> accountNumbers)
        => new(
            accountNumbers[transfer.Expense.AccountId],
            accountNumbers[transfer.Income.AccountId],
            new MoneyData(-transfer.Expense.Value.Amount, transfer.Expense.Value.Currency),
            new MoneyData(transfer.Income.Value.Amount, transfer.Income.Value.Currency),
            transfer.Income.Date,
            transfer.Income.Title,
            transfer.CreatedAt);

    private static IReadOnlyList<StepData> ToSteps(IEnumerable<IAllocationStep> steps, Dictionary<Guid, int> fundNumbers)
        => [.. steps.OrderBy(x => x.Sequence).Select(x => new StepData(fundNumbers[x.FundId], ToStepType(x.Type), x.Value))];

    private static IReadOnlyList<FundAmountData> ToAmounts(Allocation allocation, Dictionary<Guid, int> fundNumbers)
        => [.. allocation.Transactions.Select(x => new FundAmountData(fundNumbers[x.FundId], x.Amount))];

    private static StepType ToStepType(AllocationStepType type) => type switch
    {
        AllocationStepType.Fixed => StepType.Fixed,
        AllocationStepType.Percent => StepType.Percent,
        AllocationStepType.Remainder => StepType.Remainder,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
    };

    private static Dictionary<Guid, int> Number(IEnumerable<Guid> ids)
        => ids.Index().ToDictionary(x => x.Item, x => x.Index + 1);
}
