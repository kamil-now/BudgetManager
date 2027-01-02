using BudgetManager.Application.Models;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Enums;
using BudgetManager.Domain.Models;
using static BudgetManager.Application.Models.UserDataDTO;

namespace BudgetManager.Application.Mappers;

internal static class UserDataImportMapper
{
    public static UserData ToUserData(Guid ownerId, UserDataDTO data)
    {
        var budgets = new List<Budget>();
        var transfers = new List<AccountTransfer>();
        var allocations = new List<Allocation>();
        foreach (var (index, budget) in data.Budgets.Index())
        {
            budgets.Add(ToBudget(ownerId, budget, $"budgets[{index}]", transfers, allocations));
        }

        var budgetsById = data.Budgets.Zip(budgets).ToDictionary(x => x.First.Id, x => x.Second);
        foreach (var (budget, restored) in data.Budgets.Zip(budgets))
        {
            if (budget.Successor is { } successor)
            {
                restored.RestoreSuccessor(budgetsById[successor]);
            }
        }

        return new UserData(ToPreferences(data, budgetsById), budgets, transfers, allocations);
    }

    private static UserPreferences ToPreferences(UserDataDTO file, Dictionary<int, Budget> budgets)
    {
        var data = file.Preferences;
        var preferences = Restoring("preferences", () => UserPreferences.Create(
            data.Theme,
            data.DateFormat,
            data.DefaultCurrency,
            data.FavoriteCurrencies,
            data.Language));

        var fileBudgets = file.Budgets.ToDictionary(x => x.Id);
        foreach (var (index, dashboard) in data.Dashboards.Index())
        {
            var accountIds = fileBudgets[dashboard.Budget].Accounts
                .Zip(budgets[dashboard.Budget].Accounts)
                .ToDictionary(x => x.First.Id, x => x.Second.Id);
            var layout = new DashboardLayout([.. dashboard.Columns.Select(c => new DashboardColumn(c.Width, [.. c.Panels.Select(p => new DashboardPanel(p.Name, p.Height, p.Account is { } account ? accountIds[account] : null))]))]);
            Restoring($"preferences.dashboards[{index}]", () => preferences.SetDashboard(budgets[dashboard.Budget].Id, layout));
        }

        return preferences;
    }

    private static Budget ToBudget(Guid ownerId, BudgetData data, string path, List<AccountTransfer> transfers, List<Allocation> allocations)
    {
        var budget = Restoring(path, () => Budget.Restore(
            ownerId,
            data.Name,
            data.Accounts.Select(x => x.Name),
            data.Funds.Select(x => x.Name)));

        var accounts = data.Accounts.Zip(budget.Accounts).ToDictionary(x => x.First.Id, x => x.Second);
        var funds = data.Funds.Zip(budget.Funds).ToDictionary(x => x.First.Id, x => x.Second);
        var restore = new BudgetRestore(budget, accounts, funds, transfers, allocations);

        // positions come first, because incomes refer to them
        foreach (var (index, position) in (data.Positions ?? []).Index())
        {
            restore.AddPosition(position, $"{path}.positions[{index}]");
        }
        foreach (var (index, account) in data.Accounts.Index())
        {
            restore.AddAccountHistory(account, $"{path}.accounts[{index}]");
        }
        foreach (var (index, transfer) in data.Transfers.Index())
        {
            restore.AddTransfer(transfer, $"{path}.transfers[{index}]");
        }
        foreach (var (index, exchange) in data.Exchanges.Index())
        {
            restore.AddExchange(exchange, $"{path}.exchanges[{index}]");
        }
        foreach (var (index, allocation) in data.InitialAllocations.Index())
        {
            restore.AddInitialAllocation(allocation, $"{path}.initialAllocations[{index}]");
        }
        foreach (var (index, allocation) in data.Allocations.Index())
        {
            restore.AddAllocation(allocation, $"{path}.allocations[{index}]");
        }
        foreach (var (index, template) in data.AllocationTemplates.Index())
        {
            restore.AddTemplate(template, $"{path}.allocationTemplates[{index}]");
        }
        Restoring($"{path}.allocationTemplates", budget.EnsureUniqueTemplateNames);

        budget.RestoreInvestmentAccounts(data.Accounts.Where(x => x.InvestmentAccount).Select(x => accounts[x.Id].Id).ToHashSet());
        var archivedAccounts = data.Accounts.Where(x => x.Archived).Select(x => accounts[x.Id].Id).ToHashSet();
        var archivedFunds = data.Funds.Where(x => x.Archived).Select(x => funds[x.Id].Id).ToHashSet();
        Restoring(path, () => budget.RestoreArchived(archivedAccounts, archivedFunds));

        return budget;
    }

    private static void Restoring(string path, Action restore)
        => Restoring(path, () =>
        {
            restore();
            return true;
        });

    private static T Restoring<T>(string path, Func<T> restore)
    {
        try
        {
            return restore();
        }
        catch (DomainException ex)
        {
            throw new ValidationException($"{path}: {ex.Message}");
        }
    }

    private static AllocationStepType ToAllocationStepType(StepType type) => type switch
    {
        StepType.Fixed => AllocationStepType.Fixed,
        StepType.Percent => AllocationStepType.Percent,
        StepType.Remainder => AllocationStepType.Remainder,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
    };

    private sealed class BudgetRestore(Budget budget, Dictionary<int, Account> accounts, Dictionary<int, Fund> funds, List<AccountTransfer> transfers, List<Allocation> allocations)
    {
        private readonly Dictionary<int, Position> positions = [];

        public void AddPosition(PositionData data, string path)
        {
            Allocation? allocation = null;
            var position = Restoring(path, () => Position.Restore(
                accounts[data.Account],
                funds[data.Fund],
                data.Name,
                data.OpenedOn.ToUniversalTime(),
                new Money(data.OpeningValue, data.Currency),
                data.Value,
                data.ValueDate?.ToUniversalTime(),
                data.Closed,
                data.TaxPercent,
                data.EarlierPayouts.Select(x => new Payout(x.Date.ToUniversalTime(), x.Amount)),
                out allocation));
            positions.Add(data.Id, Created(position, data.CreatedAt));

            if (position.Result is { } result && data.ResultCreatedAt is { } resultCreatedAt)
            {
                Created(result, resultCreatedAt);
                if (allocation is not null)
                {
                    Created(allocation, resultCreatedAt);
                }
            }
            if (allocation is not null)
            {
                allocations.Add(allocation);
            }
        }

        public void AddAccountHistory(AccountData data, string path)
        {
            var account = accounts[data.Id];
            foreach (var initial in data.InitialBalances)
            {
                account.Transactions.Add(Created(AccountTransaction.RestoreInitialBalance(account, new Money(initial.Amount, initial.Currency), initial.Title), initial.CreatedAt));
            }
            foreach (var (index, income) in data.Incomes.Index())
            {
                var incomePath = $"{path}.incomes[{index}]";
                var position = income.Position is { } number ? positions[number] : null;
                var transaction = Created(Restoring(incomePath, () => AccountTransaction.Create(account, new Money(income.Amount, income.Currency), income.Date.ToUniversalTime(), income.Title, position: position)), income.CreatedAt);
                account.Transactions.Add(transaction);
                if (income.Allocation is { } allocation)
                {
                    allocations.Add(Created(Restoring($"{incomePath}.allocation", () => Allocation.RestoreForIncome(transaction, ToSteps(allocation.Steps), ToAmounts(allocation.Amounts), FundsOf(allocation.Steps))), income.CreatedAt));
                }
            }
            foreach (var (index, expense) in data.Expenses.Index())
            {
                var fund = expense.Fund is { } number ? funds[number] : null;
                account.Transactions.Add(Created(Restoring($"{path}.expenses[{index}]", () => AccountTransaction.Create(account, new Money(-expense.Amount, expense.Currency), expense.Date.ToUniversalTime(), expense.Title, fund)), expense.CreatedAt));
            }
        }

        public void AddTransfer(TransferData data, string path)
        {
            var transfer = Restoring(path, () => AccountTransfer.Transfer(accounts[data.From], accounts[data.To], new Money(data.Amount, data.Currency), data.Date.ToUniversalTime(), data.Title));
            AddTransfer(transfer, data.CreatedAt);
        }

        public void AddExchange(ExchangeData data, string path)
        {
            var transfer = Restoring(path, () => AccountTransfer.Exchange(
                accounts[data.From],
                accounts[data.To],
                new Money(data.Sold.Amount, data.Sold.Currency),
                new Money(data.Bought.Amount, data.Bought.Currency),
                data.Date.ToUniversalTime(),
                data.Title));
            AddTransfer(transfer, data.CreatedAt);
        }

        public void AddInitialAllocation(InitialAllocationData data, string path)
            => allocations.Add(Created(Restoring(path, () => Allocation.RestoreInitial(budget.Id, data.Currency, data.Title, ToSteps(data.Steps), ToAmounts(data.Amounts), FundsOf(data.Steps))), data.CreatedAt));

        public void AddAllocation(AllocationData data, string path)
            => allocations.Add(Created(Restoring(path, () => Allocation.Restore(budget.Id, data.Currency, data.Date.ToUniversalTime(), data.Title, ToSteps(data.Steps), ToAmounts(data.Amounts), FundsOf(data.Steps))), data.CreatedAt));

        public void AddTemplate(AllocationTemplateData data, string path)
            => Restoring(path, () => budget.RestoreAllocationTemplate(data.Name, ToSteps(data.Steps), FundsOf(data.Steps)));

        private void AddTransfer(AccountTransfer transfer, DateTimeOffset createdAt)
        {
            Created(transfer.Expense, createdAt);
            Created(transfer.Income, createdAt);
            transfers.Add(Created(transfer, createdAt));
        }

        private static T Created<T>(T entity, DateTimeOffset createdAt) where T : Entity
        {
            entity.CreatedAt = createdAt.ToUniversalTime();
            return entity;
        }

        private AllocationStepDTO[] ToSteps(IReadOnlyList<StepData> steps)
            => [.. steps.Select((x, index) => new AllocationStepDTO(funds[x.Fund].Id, index, ToAllocationStepType(x.Type), x.Value))];

        private Fund[] FundsOf(IReadOnlyList<StepData> steps) => [.. steps.Select(x => funds[x.Fund])];

        private FundAmount[] ToAmounts(IReadOnlyList<FundAmountData> amounts)
            => [.. amounts.Select(x => new FundAmount(funds[x.Fund].Id, x.Amount))];
    }
}
