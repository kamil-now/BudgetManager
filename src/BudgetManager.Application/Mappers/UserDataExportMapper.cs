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
        var transfersByBudget = data.Transfers.ToLookup(x => x.Expense.Account.BudgetId);
        var allocationsByBudget = data.Allocations.ToLookup(x => x.BudgetId);
        var budgetNumbers = Number(data.Budgets.Select(x => x.Id));

        return new UserDataFileDTO(
            FormatVersion,
            DateTimeOffset.UtcNow,
            new UserDataFileDTO.UserInfo(name, email),
            new UserDataDTO(
                ToPreferencesData(data.Preferences, data.Budgets, budgetNumbers),
                [.. data.Budgets.Select(x => ToBudget(x, budgetNumbers, transfersByBudget[x.Id], allocationsByBudget[x.Id]))]));
    }

    private static PreferencesData ToPreferencesData(UserPreferences preferences, IReadOnlyList<Budget> budgets, Dictionary<Guid, int> budgetNumbers)
        => new(
            preferences.Theme,
            preferences.DateFormat,
            preferences.DefaultCurrency,
            [.. preferences.FavoriteCurrencies],
            preferences.Language,
            [.. budgets.Where(x => preferences.Dashboards.ContainsKey(x.Id)).Select(x => ToDashboardData(budgetNumbers[x.Id], preferences.Dashboards[x.Id], Number(x.Accounts.Select(a => a.Id))))]);

    private static DashboardData ToDashboardData(int budget, DashboardLayout dashboard, Dictionary<Guid, int> accountNumbers)
        => new(budget, [.. dashboard.Columns.Select(c => new DashboardColumnData(c.Width, [.. c.Panels.Select(p => new DashboardPanelData(p.Name, p.Height, p.AccountId is { } id ? accountNumbers[id] : null))]))]);

    private static BudgetData ToBudget(Budget budget, Dictionary<Guid, int> budgetNumbers, IEnumerable<AccountTransfer> transfers, IEnumerable<Allocation> allocations)
    {
        var accountNumbers = Number(budget.Accounts.Select(x => x.Id));
        var fundNumbers = Number(budget.Funds.Select(x => x.Id));
        var positions = budget.Accounts.SelectMany(x => x.Positions).OrderBy(x => x.CreatedAt).ThenBy(x => x.Id).ToArray();
        var positionNumbers = Number(positions.Select(x => x.Id));
        // transactions that the file holds as a part of something else
        var otherTransactionIds = transfers.SelectMany(x => new[] { x.IncomeId, x.ExpenseId })
            .Concat(positions.Select(x => x.ResultId).OfType<Guid>())
            .ToHashSet();
        var allocationsByIncome = allocations.Where(x => x.IncomeId is not null).ToDictionary(x => x.IncomeId!.Value);

        return new BudgetData(
            budgetNumbers[budget.Id],
            budget.SuccessorId is { } successorId ? budgetNumbers[successorId] : null,
            budget.Name,
            [.. budget.Accounts.Select(x => ToAccount(x, accountNumbers[x.Id], otherTransactionIds, allocationsByIncome, fundNumbers, positionNumbers))],
            [.. budget.Funds.Select(x => new FundData(fundNumbers[x.Id], x.Name, x.IsArchived))],
            [.. transfers.Where(x => !x.IsExchange).Select(x => ToTransfer(x, accountNumbers))],
            [.. transfers.Where(x => x.IsExchange).Select(x => ToExchange(x, accountNumbers))],
            [.. allocations.Where(x => x.IsInitial).Select(x => new InitialAllocationData(x.Currency, x.Title, x.CreatedAt, ToSteps(x.Steps, fundNumbers), ToAmounts(x, fundNumbers)))],
            [.. allocations.Where(x => x is { IsInitial: false, IncomeId: null }).Select(x => new AllocationData(x.Date, x.Currency, x.Title, x.CreatedAt, ToSteps(x.Steps, fundNumbers), ToAmounts(x, fundNumbers)))],
            [.. budget.AllocationTemplates.Select(x => new AllocationTemplateData(x.Name, ToSteps(x.Steps, fundNumbers)))],
            [.. positions.Select(x => ToPosition(x, positionNumbers[x.Id], accountNumbers, fundNumbers))]);
    }

    private static PositionData ToPosition(Position position, int number, Dictionary<Guid, int> accountNumbers, Dictionary<Guid, int> fundNumbers)
        => new(
            number,
            accountNumbers[position.AccountId],
            fundNumbers[position.FundId],
            position.Name,
            position.OpenedOn,
            position.OpeningValue.Amount,
            position.OpeningValue.Currency,
            position.LastValue,
            position.LastValueDate,
            position.IsClosed,
            position.TaxPercent,
            position.CreatedAt,
            position.Result?.CreatedAt,
            [.. position.EarlierPayouts.Select(x => new PayoutData(x.Date, x.Amount))]);

    private static AccountData ToAccount(
        Account account,
        int number,
        HashSet<Guid> otherTransactionIds,
        Dictionary<Guid, Allocation> allocationsByIncome,
        Dictionary<Guid, int> fundNumbers,
        Dictionary<Guid, int> positionNumbers)
    {
        var transactions = account.Transactions.Where(x => !x.IsInitial && !otherTransactionIds.Contains(x.Id)).ToArray();

        return new AccountData(
            number,
            account.Name,
            account.IsArchived,
            [.. account.Transactions.Where(x => x.IsInitial).Select(x => new InitialBalanceData(x.Value.Amount, x.Value.Currency, x.Title, x.CreatedAt))],
            [.. transactions.Where(x => x.Value.Amount > 0).Select(x => new IncomeData(
                x.Value.Amount,
                x.Value.Currency,
                x.Date,
                x.Title,
                x.CreatedAt,
                allocationsByIncome.TryGetValue(x.Id, out var allocation) ? new IncomeAllocationData(ToSteps(allocation.Steps, fundNumbers), ToAmounts(allocation, fundNumbers)) : null,
                x.PositionId is { } positionId ? positionNumbers[positionId] : null))],
            [.. transactions.Where(x => x.Value.Amount < 0).Select(x => new ExpenseData(
                -x.Value.Amount,
                x.Value.Currency,
                x.Date,
                x.Title,
                x.CreatedAt,
                x.FundId is { } fundId ? fundNumbers[fundId] : null))],
            account.IsInvestmentAccount);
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
