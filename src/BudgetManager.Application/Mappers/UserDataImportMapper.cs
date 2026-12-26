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
        var ledgers = new List<Ledger>();
        var transfers = new List<AccountTransfer>();
        var allocations = new List<Allocation>();
        foreach (var (index, ledger) in data.Ledgers.Index())
        {
            ledgers.Add(ToLedger(ownerId, ledger, $"ledgers[{index}]", transfers, allocations));
        }

        return new UserData(ToPreferences(data.Preferences), ledgers, transfers, allocations);
    }

    private static UserPreferences ToPreferences(PreferencesData preferences)
        => Restoring("preferences", () => UserPreferences.Create(
            preferences.Theme,
            preferences.DateFormat,
            preferences.DefaultCurrency,
            preferences.FavoriteCurrencies,
            preferences.Language,
            new DashboardLayout([.. preferences.Dashboard.Columns.Select(c => new DashboardColumn(c.Width, [.. c.Panels.Select(p => new DashboardPanel(p.Name, p.Height))]))])));

    private static Ledger ToLedger(Guid ownerId, LedgerData data, string path, List<AccountTransfer> transfers, List<Allocation> allocations)
    {
        var ledger = Restoring(path, () => Ledger.Restore(
            ownerId,
            data.Name,
            data.Accounts.Select(x => x.Name),
            data.Budgets.Select(x => (x.Name, x.Funds.Select(f => f.Name)))));

        var accounts = data.Accounts.Zip(ledger.Accounts).ToDictionary(x => x.First.Id, x => x.Second);
        var funds = data.Budgets.SelectMany(x => x.Funds).Zip(ledger.Budgets.SelectMany(x => x.Funds)).ToDictionary(x => x.First.Id, x => x.Second);
        var restore = new LedgerRestore(ledger, accounts, funds, transfers, allocations);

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
        Restoring($"{path}.allocationTemplates", ledger.EnsureUniqueTemplateNames);

        var archivedAccounts = data.Accounts.Where(x => x.Archived).Select(x => accounts[x.Id].Id).ToHashSet();
        var archivedFunds = data.Budgets.SelectMany(x => x.Funds).Where(x => x.Archived).Select(x => funds[x.Id].Id).ToHashSet();
        Restoring(path, () => ledger.RestoreArchived(archivedAccounts, archivedFunds));

        return ledger;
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

    private sealed class LedgerRestore(Ledger ledger, Dictionary<int, Account> accounts, Dictionary<int, Fund> funds, List<AccountTransfer> transfers, List<Allocation> allocations)
    {
        public void AddAccountHistory(AccountData data, string path)
        {
            var account = accounts[data.Id];
            if (data.InitialBalance is { } initial)
            {
                account.Transactions.Add(Created(AccountTransaction.RestoreInitialBalance(account, new Money(initial.Amount, initial.Currency), initial.Title), initial.CreatedAt));
            }
            foreach (var (index, income) in data.Incomes.Index())
            {
                var incomePath = $"{path}.incomes[{index}]";
                var transaction = Created(Restoring(incomePath, () => AccountTransaction.Create(account, new Money(income.Amount, income.Currency), income.Date.ToUniversalTime(), income.Title)), income.CreatedAt);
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
            => allocations.Add(Created(Restoring(path, () => Allocation.RestoreInitial(ledger.Id, data.Currency, data.Title, ToSteps(data.Steps), ToAmounts(data.Amounts), FundsOf(data.Steps))), data.CreatedAt));

        public void AddAllocation(AllocationData data, string path)
            => allocations.Add(Created(Restoring(path, () => Allocation.Restore(ledger.Id, data.Currency, data.Date.ToUniversalTime(), data.Title, ToSteps(data.Steps), ToAmounts(data.Amounts), FundsOf(data.Steps))), data.CreatedAt));

        public void AddTemplate(AllocationTemplateData data, string path)
            => Restoring(path, () => ledger.RestoreAllocationTemplate(data.Name, ToSteps(data.Steps), FundsOf(data.Steps)));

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
