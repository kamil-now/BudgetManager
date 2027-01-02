using BudgetManager.Application.Models;
using BudgetManager.Domain;
using static BudgetManager.Application.Models.UserDataDTO;

namespace BudgetManager.Application.Validators;

/// <summary>
/// Checks what no domain type enforces. Names passed to the extensions are paths, so a message shows the item of the file.
/// </summary>
public static class UserDataValidator
{
    public static void EnsureValid(this UserDataDTO data)
    {
        EnsureValidPreferences(data.Preferences);
        foreach (var (index, budget) in data.Budgets.Index())
        {
            EnsureValidBudget(budget, $"budgets[{index}]");
        }
        EnsureValidSuccessors(data.Budgets);
        EnsureValidDashboards(data.Preferences.Dashboards, data.Budgets);
    }

    private static void EnsureValidPreferences(PreferencesData preferences)
        => new UserPreferencesDTO(preferences.Theme, preferences.DateFormat, preferences.DefaultCurrency, preferences.FavoriteCurrencies, preferences.Language)
            .EnsureValidPreferences();

    private static void EnsureValidDashboards(IReadOnlyList<DashboardData> dashboards, IReadOnlyList<BudgetData> budgets)
    {
        EnsureUnique(dashboards.Select(x => x.Budget), "preferences.dashboards budget");
        var budgetsById = budgets.ToDictionary(x => x.Id);
        var ids = budgetsById.Keys.ToHashSet();
        foreach (var (index, dashboard) in dashboards.Index())
        {
            EnsureKnown(dashboard.Budget, ids, $"preferences.dashboards[{index}] budget", "the file");
            var accounts = budgetsById[dashboard.Budget].Accounts.Select(x => x.Id).ToHashSet();
            foreach (var account in dashboard.Columns.SelectMany(x => x.Panels).Select(x => x.Account).OfType<int>())
            {
                EnsureKnown(account, accounts, $"preferences.dashboards[{index}] account", "its budget");
            }
        }
    }

    private static void EnsureValidSuccessors(IReadOnlyList<BudgetData> budgets)
    {
        var ids = EnsureUnique(budgets.Select(x => x.Id), "budgets id");
        foreach (var (index, budget) in budgets.Index())
        {
            if (budget.Successor is { } successor)
            {
                EnsureKnown(successor, ids, $"budgets[{index}] successor", "the file");
            }
        }
        var successors = EnsureUnique(budgets.Select(x => x.Successor).OfType<int>(), "budgets successor");

        // As no successor is shared, a budget that cannot be reached from one without a predecessor is a part of a cycle.
        var successorsById = budgets.ToDictionary(x => x.Id, x => x.Successor);
        var reached = new HashSet<int>();
        foreach (var first in ids.Except(successors))
        {
            for (int? next = first; next is { } id; next = successorsById[id])
            {
                reached.Add(id);
            }
        }
        foreach (var (index, budget) in budgets.Index())
        {
            if (!reached.Contains(budget.Id))
            {
                throw new ValidationException($"budgets[{index}] successor leads back to the budget itself.");
            }
        }
    }

    private static void EnsureValidBudget(BudgetData budget, string path)
    {
        EnsureValidName(budget.Name, $"{path} name");

        var accounts = EnsureUnique(budget.Accounts.Select(x => x.Id), $"{path}.accounts id");
        var funds = EnsureUnique(budget.Funds.Select(x => x.Id), $"{path}.funds id");

        var positions = EnsureUnique((budget.Positions ?? []).Select(x => x.Id), $"{path}.positions id");

        foreach (var (index, position) in (budget.Positions ?? []).Index())
        {
            EnsureValidPosition(position, accounts, funds, $"{path}.positions[{index}]");
        }
        foreach (var (index, account) in budget.Accounts.Index())
        {
            EnsureValidAccount(account, funds, positions, $"{path}.accounts[{index}]");
        }
        foreach (var (index, fund) in budget.Funds.Index())
        {
            EnsureValidName(fund.Name, $"{path}.funds[{index}] name");
        }
        foreach (var (index, transfer) in budget.Transfers.Index())
        {
            var transferPath = $"{path}.transfers[{index}]";
            EnsureKnown(transfer.From, accounts, $"{transferPath} from account");
            EnsureKnown(transfer.To, accounts, $"{transferPath} to account");
            EnsureValidTransaction(transfer.Amount, transfer.Currency, transfer.Title, transferPath);
        }
        foreach (var (index, exchange) in budget.Exchanges.Index())
        {
            var exchangePath = $"{path}.exchanges[{index}]";
            EnsureKnown(exchange.From, accounts, $"{exchangePath} from account");
            EnsureKnown(exchange.To, accounts, $"{exchangePath} to account");
            EnsureValidTransaction(exchange.Sold.Amount, exchange.Sold.Currency, exchange.Title, $"{exchangePath}.sold");
            EnsureValidTransaction(exchange.Bought.Amount, exchange.Bought.Currency, exchange.Title, $"{exchangePath}.bought");
        }
        foreach (var (index, allocation) in budget.InitialAllocations.Index())
        {
            var allocationPath = $"{path}.initialAllocations[{index}]";
            EnsureValidAllocation(allocation.Currency, allocation.Title, allocation.Steps, allocation.Amounts, funds, allocationPath);
        }
        foreach (var (index, allocation) in budget.Allocations.Index())
        {
            var allocationPath = $"{path}.allocations[{index}]";
            EnsureValidAllocation(allocation.Currency, allocation.Title, allocation.Steps, allocation.Amounts, funds, allocationPath);
        }
        foreach (var (index, template) in budget.AllocationTemplates.Index())
        {
            var templatePath = $"{path}.allocationTemplates[{index}]";
            EnsureValidName(template.Name, $"{templatePath} name");
            EnsureValidSteps(template.Steps, funds, templatePath);
        }
    }

    private static void EnsureValidPosition(PositionData position, HashSet<int> accounts, HashSet<int> funds, string path)
    {
        EnsureKnown(position.Account, accounts, $"{path} account");
        EnsureKnown(position.Fund, funds, $"{path} fund");
        EnsureValidName(position.Name, $"{path} name");
        position.Currency.EnsureValidCurrency($"{path} currency");
        position.OpeningValue.EnsureValidAmount($"{path} openingValue");
        position.Value?.EnsureValidAmount($"{path} value");
        position.TaxPercent?.EnsureValidPercent($"{path} taxPercent");
        position.EarlierPayouts.EnsureNotLongerThan(Constants.MaxEarlierPayouts, $"{path} earlierPayouts");
        foreach (var (index, payout) in position.EarlierPayouts.Index())
        {
            payout.Amount.EnsureValidAmount($"{path}.earlierPayouts[{index}] amount");
        }
    }

    private static void EnsureValidAccount(AccountData account, HashSet<int> funds, HashSet<int> positions, string path)
    {
        EnsureValidName(account.Name, $"{path} name");
        foreach (var (index, initial) in account.InitialBalances.Index())
        {
            EnsureValidTransaction(initial.Amount, initial.Currency, initial.Title, $"{path}.initialBalances[{index}]");
        }
        EnsureUnique(account.InitialBalances.Select(x => x.Currency), $"{path}.initialBalances currency");

        foreach (var (index, income) in account.Incomes.Index())
        {
            var incomePath = $"{path}.incomes[{index}]";
            income.Amount.EnsurePositive($"{incomePath} amount");
            EnsureValidTransaction(income.Amount, income.Currency, income.Title, incomePath);
            if (income.Position is { } position)
            {
                EnsureKnown(position, positions, $"{incomePath} position");
            }
            if (income.Allocation is { } allocation)
            {
                EnsureValidSteps(allocation.Steps, funds, $"{incomePath}.allocation");
                EnsureValidAmounts(allocation.Amounts, funds, $"{incomePath}.allocation");
            }
        }
        foreach (var (index, expense) in account.Expenses.Index())
        {
            var expensePath = $"{path}.expenses[{index}]";
            expense.Amount.EnsurePositive($"{expensePath} amount");
            EnsureValidTransaction(expense.Amount, expense.Currency, expense.Title, expensePath);
            if (expense.Fund is { } fund)
            {
                EnsureKnown(fund, funds, $"{expensePath} fund");
            }
        }
    }

    private static void EnsureValidAllocation(string currency, string? title, IReadOnlyList<StepData> steps, IReadOnlyList<FundAmountData> amounts, HashSet<int> funds, string path)
    {
        currency.EnsureValidCurrency($"{path} currency");
        EnsureValidTitle(title, path);
        EnsureValidSteps(steps, funds, path);
        EnsureValidAmounts(amounts, funds, path);
    }

    private static void EnsureValidSteps(IReadOnlyList<StepData> steps, HashSet<int> funds, string path)
    {
        foreach (var (index, step) in steps.Index())
        {
            var stepPath = $"{path}.steps[{index}]";
            EnsureKnown(step.Fund, funds, $"{stepPath} fund");
            if (step.Type == StepType.Fixed)
            {
                step.Value?.EnsureValidAmount($"{stepPath} amount");
            }
            else if (step.Type == StepType.Percent)
            {
                step.Value?.EnsureValidPercent($"{stepPath} percent");
            }
        }
    }

    private static void EnsureValidAmounts(IReadOnlyList<FundAmountData> amounts, HashSet<int> funds, string path)
    {
        foreach (var (index, amount) in amounts.Index())
        {
            var amountPath = $"{path}.amounts[{index}]";
            EnsureKnown(amount.Fund, funds, $"{amountPath} fund");
            amount.Amount.EnsureValidAmount($"{amountPath} amount");
        }
    }

    private static void EnsureValidTransaction(decimal amount, string currency, string? title, string path)
    {
        currency.EnsureValidCurrency($"{path} currency");
        amount.EnsureValidAmount($"{path} amount");
        EnsureValidTitle(title, path);
    }

    private static void EnsureValidTitle(string? title, string path)
        => title?.EnsureNotLongerThan(Constants.MaxTitleLength, $"{path} title");

    private static void EnsureValidName(string name, string path)
        => name.EnsureNotEmpty(path).EnsureNotLongerThan(Constants.MaxNameLength, path);

    private static HashSet<T> EnsureUnique<T>(IEnumerable<T> keys, string path)
    {
        var duplicate = keys.GroupBy(x => x).FirstOrDefault(x => x.Count() > 1);
        if (duplicate is not null)
        {
            throw new ValidationException($"{path} {duplicate.Key} is used more than once.");
        }
        return keys.ToHashSet();
    }

    private static void EnsureKnown(int id, HashSet<int> known, string path, string container = "the budget")
    {
        if (!known.Contains(id))
        {
            throw new ValidationException($"{path} {id} does not exist in {container}.");
        }
    }
}
