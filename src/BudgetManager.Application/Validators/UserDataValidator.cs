using BudgetManager.Application.Models;
using BudgetManager.Domain;
using BudgetManager.Domain.Models;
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
        foreach (var (index, ledger) in data.Ledgers.Index())
        {
            EnsureValidLedger(ledger, $"ledgers[{index}]");
        }
    }

    private static void EnsureValidPreferences(PreferencesData preferences)
    {
        var dashboard = new DashboardLayout([.. preferences.Dashboard.Columns.Select(c => new DashboardColumn(c.Width, [.. c.Panels.Select(p => new DashboardPanel(p.Name, p.Height))]))]);

        new UserPreferencesDTO(preferences.Theme, preferences.DateFormat, preferences.DefaultCurrency, preferences.FavoriteCurrencies, preferences.Language, dashboard)
            .EnsureValidPreferences();
    }

    private static void EnsureValidLedger(LedgerData ledger, string path)
    {
        EnsureValidName(ledger.Name, $"{path} name");

        var accounts = EnsureUniqueIds(ledger.Accounts.Select(x => x.Id), $"{path}.accounts");
        var funds = EnsureUniqueIds(ledger.Budgets.SelectMany(x => x.Funds).Select(x => x.Id), $"{path}.budgets funds");

        foreach (var (index, account) in ledger.Accounts.Index())
        {
            EnsureValidAccount(account, funds, $"{path}.accounts[{index}]");
        }
        foreach (var (index, budget) in ledger.Budgets.Index())
        {
            EnsureValidName(budget.Name, $"{path}.budgets[{index}] name");
            foreach (var (fundIndex, fund) in budget.Funds.Index())
            {
                EnsureValidName(fund.Name, $"{path}.budgets[{index}].funds[{fundIndex}] name");
            }
        }
        foreach (var (index, transfer) in ledger.Transfers.Index())
        {
            var transferPath = $"{path}.transfers[{index}]";
            EnsureKnown(transfer.From, accounts, $"{transferPath} from account");
            EnsureKnown(transfer.To, accounts, $"{transferPath} to account");
            EnsureValidTransaction(transfer.Amount, transfer.Currency, transfer.Title, transferPath);
        }
        foreach (var (index, exchange) in ledger.Exchanges.Index())
        {
            var exchangePath = $"{path}.exchanges[{index}]";
            EnsureKnown(exchange.From, accounts, $"{exchangePath} from account");
            EnsureKnown(exchange.To, accounts, $"{exchangePath} to account");
            EnsureValidTransaction(exchange.Sold.Amount, exchange.Sold.Currency, exchange.Title, $"{exchangePath}.sold");
            EnsureValidTransaction(exchange.Bought.Amount, exchange.Bought.Currency, exchange.Title, $"{exchangePath}.bought");
        }
        foreach (var (index, allocation) in ledger.InitialAllocations.Index())
        {
            var allocationPath = $"{path}.initialAllocations[{index}]";
            EnsureValidAllocation(allocation.Currency, allocation.Title, allocation.Steps, allocation.Amounts, funds, allocationPath);
        }
        foreach (var (index, allocation) in ledger.Allocations.Index())
        {
            var allocationPath = $"{path}.allocations[{index}]";
            EnsureValidAllocation(allocation.Currency, allocation.Title, allocation.Steps, allocation.Amounts, funds, allocationPath);
        }
        foreach (var (index, template) in ledger.AllocationTemplates.Index())
        {
            var templatePath = $"{path}.allocationTemplates[{index}]";
            EnsureValidName(template.Name, $"{templatePath} name");
            EnsureValidSteps(template.Steps, funds, templatePath);
        }
    }

    private static void EnsureValidAccount(AccountData account, HashSet<int> funds, string path)
    {
        EnsureValidName(account.Name, $"{path} name");
        if (account.InitialBalance is { } initial)
        {
            EnsureValidTransaction(initial.Amount, initial.Currency, initial.Title, $"{path}.initialBalance");
        }

        foreach (var (index, income) in account.Incomes.Index())
        {
            var incomePath = $"{path}.incomes[{index}]";
            income.Amount.EnsurePositive($"{incomePath} amount");
            EnsureValidTransaction(income.Amount, income.Currency, income.Title, incomePath);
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

    private static HashSet<int> EnsureUniqueIds(IEnumerable<int> ids, string path)
    {
        var duplicate = ids.GroupBy(x => x).FirstOrDefault(x => x.Count() > 1);
        if (duplicate is not null)
        {
            throw new ValidationException($"{path} id {duplicate.Key} is used more than once.");
        }
        return ids.ToHashSet();
    }

    private static void EnsureKnown(int id, HashSet<int> known, string path)
    {
        if (!known.Contains(id))
        {
            throw new ValidationException($"{path} {id} does not exist in the ledger.");
        }
    }
}
