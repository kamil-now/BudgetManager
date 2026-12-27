using BudgetManager.Application.Models;
using BudgetManager.Domain;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Enums;
using BudgetManager.Domain.Models;

namespace BudgetManager.Application.Mappers;

public static class DemoBuilder
{
    private const string EmailDomain = "demo.invalid";

    public static DemoData Build(DemoUsersPreset preset, string language, DateTimeOffset now, DateTimeOffset expiresAt, string hashedPassword)
    {
        var demoId = Guid.NewGuid();
        var today = new DateTimeOffset(now.UtcDateTime.Date, TimeSpan.Zero);
        var clock = new Clock(now);

        var users = new List<DemoData.UserData>();
        foreach (var (sequence, source) in preset.Users.Index())
        {
            var userId = Guid.NewGuid();
            var user = new User
            {
                Id = userId,
                Name = source.Title,
                Email = $"{userId}@{EmailDomain}",
                HashedPassword = hashedPassword,
                Preferences = UserPreferences.Create("system", preset.DateFormat, preset.Currency, preset.FavoriteCurrencies, language, DashboardLayout.Default),
            };
            var demoUser = new DemoUser { DemoId = demoId, UserId = userId, Description = source.Description, Sequence = sequence, ExpiresAt = expiresAt };

            var ledgers = new List<Ledger>();
            var transfers = new List<AccountTransfer>();
            var allocations = new List<Allocation>();
            foreach (var ledger in source.Ledgers)
            {
                ledgers.Add(new LedgerBuilder(preset, source.Title, ledger, userId, today, clock, transfers, allocations).Build());
            }

            users.Add(new DemoData.UserData(user, demoUser, ledgers, transfers, allocations));
        }
        return new DemoData(users);
    }

    private sealed class Clock(DateTimeOffset start)
    {
        private DateTimeOffset _last = start;

        // a microsecond is the smallest step the database keeps
        public DateTimeOffset Next() => _last = _last.AddMicroseconds(1);
    }

    private sealed class LedgerBuilder(
        DemoUsersPreset preset,
        string userTitle,
        DemoUsersPreset.Ledger source,
        Guid ownerId,
        DateTimeOffset today,
        Clock clock,
        List<AccountTransfer> transfers,
        List<Allocation> allocations)
    {
        private Ledger _ledger = null!;
        private IReadOnlyCollection<Fund> _funds = null!;

        private sealed record Event(DateTimeOffset Date, string Title, Action Apply);

        public Ledger Build()
        {
            Run("setup", Setup);

            // the sort is stable, so within a day the kinds keep this order: money comes in before it is spent
            Event[] events =
            [
                .. Dated(source.Incomes, Income),
                .. Dated(source.Transfers, Transfer),
                .. Dated(source.Exchanges, Exchange),
                .. Dated(source.Moves, Move),
                .. Dated(source.Expenses, Expense),
            ];
            foreach (var item in events.OrderBy(x => x.Date))
            {
                Run(item.Title, item.Apply);
            }

            Run("archiving", Archive);

            return _ledger;
        }

        private void Setup()
        {
            _ledger = Ledger.Create(
                ownerId,
                source.Name,
                source.Accounts.Select(x => (x.Name, new Money(x.Balance, x.Currency ?? preset.Currency))),
                source.Budgets.Select(x => (x.Name, x.Funds.Select(f => f.Name))));
            _funds = [.. _ledger.Budgets.SelectMany(x => x.Funds)];

            var initial = _ledger.AllocateInitialBalances(source.Budgets
                .SelectMany(budget => budget.Funds.Where(f => f.Balance > 0).Select(f => (budget.Name, f.Name, new Money(f.Balance, preset.Currency)))));
            foreach (var allocation in initial)
            {
                Add(allocation);
            }
        }

        private void Archive()
        {
            foreach (var account in source.Accounts.Where(x => x.Archived))
            {
                _ledger.UpdateAccount(AccountOf(account.Name), account.Name, true);
            }
        }

        private IEnumerable<Event> Dated<T>(IEnumerable<T> rows, Action<T, DateTimeOffset> apply) where T : DemoUsersPreset.Row
            => rows.SelectMany(row => DatesOf(row).Select(date => new Event(date, row.Title, () => apply(row, date))));

        private IEnumerable<DateTimeOffset> DatesOf(DemoUsersPreset.Row row)
        {
            if (row.Day is < 1 or > 31)
            {
                throw Failure(row.Title, $"day {row.Day} is not a day of a month");
            }
            if (row.Month > 0 || row.Month <= -preset.Months)
            {
                throw Failure(row.Title, $"month {row.Month} is outside of the history of {preset.Months} months");
            }

            var currentMonth = today.AddDays(1 - today.Day);
            var offsets = row.Month is { } month ? [month] : Enumerable.Range(1 - preset.Months, preset.Months);
            return offsets
                .Select(offset => currentMonth.AddMonths(offset))
                .Select(first => first.AddDays(Math.Min(row.Day, DateTime.DaysInMonth(first.Year, first.Month)) - 1))
                .Where(date => date <= today);
        }

        private void Income(DemoUsersPreset.Income row, DateTimeOffset date)
        {
            var transaction = AccountTransaction.Create(AccountOf(row.Account), MoneyOf(row.Account, row.Amount), date, row.Title);
            Add(transaction);

            if (row.Split.Count == 0 && row.Rest is null)
            {
                return;
            }

            var steps = row.Split.Select((x, i) => FixedStep(x.Key, x.Value, i)).ToList();
            if (row.Rest is not null)
            {
                steps.Add(RemainderStep(row.Rest, steps.Count));
            }
            Add(Allocation.CreateForIncome(transaction, steps, _funds));
        }

        private void Expense(DemoUsersPreset.Expense row, DateTimeOffset date)
        {
            var fund = row.Fund is null ? null : FundOf(row.Fund);
            Add(AccountTransaction.Create(AccountOf(row.Account), MoneyOf(row.Account, -row.Amount), date, row.Title, fund));
        }

        private void Transfer(DemoUsersPreset.Transfer row, DateTimeOffset date)
            => Add(AccountTransfer.Transfer(AccountOf(row.From), AccountOf(row.To), MoneyOf(row.From, row.Amount), date, row.Title));

        private void Exchange(DemoUsersPreset.Exchange row, DateTimeOffset date)
        {
            var sell = MoneyOf(row.From, row.Sell);
            var buy = MoneyOf(row.To, row.Buy);
            Add(AccountTransfer.Exchange(AccountOf(row.From), AccountOf(row.To), sell, buy, date, row.Title));

            if (row.Fund is not null)
            {
                Add(Allocation.Create(_ledger.Id, sell, date, row.Title, [FixedStep(row.Fund, -row.Sell, 0)], _funds));
                Add(Allocation.Create(_ledger.Id, buy, date, row.Title, [RemainderStep(row.Fund, 0)], _funds));
            }
        }

        private void Move(DemoUsersPreset.Move row, DateTimeOffset date)
            => Add(Allocation.Create(
                _ledger.Id,
                new Money(row.Amount, preset.Currency),
                date,
                row.Title,
                [FixedStep(row.From, -row.Amount, 0), FixedStep(row.To, row.Amount, 1)],
                _funds));

        private void Add(AccountTransaction transaction)
        {
            transaction.CreatedAt = clock.Next();
            transaction.Account.Transactions.Add(transaction);
        }

        private void Add(AccountTransfer transfer)
        {
            Add(transfer.Expense);
            Add(transfer.Income);
            transfer.CreatedAt = clock.Next();
            transfers.Add(transfer);
        }

        private void Add(Allocation allocation)
        {
            allocation.CreatedAt = clock.Next();
            allocations.Add(allocation);
        }

        private AllocationStepDTO FixedStep(string fund, decimal amount, int sequence)
            => new(FundOf(fund).Id, sequence, AllocationStepType.Fixed, amount);

        private AllocationStepDTO RemainderStep(string fund, int sequence)
            => new(FundOf(fund).Id, sequence, AllocationStepType.Remainder);

        private Money MoneyOf(string account, decimal amount)
        {
            var row = source.Accounts.FirstOrDefault(x => x.Name == account) ?? throw UnknownAccount(account);
            return new Money(amount, row.Currency ?? preset.Currency);
        }

        private Account AccountOf(string name)
            => _ledger.Accounts.SingleOrDefault(x => x.Name == name) ?? throw UnknownAccount(name);

        private Fund FundOf(string name)
        {
            var matches = _funds.Where(x => x.Name == name).ToArray();
            return matches.Length switch
            {
                0 => throw new InvalidOperationException($"fund '{name}' does not exist"),
                1 => matches[0],
                _ => throw new InvalidOperationException($"fund '{name}' exists in more than one budget"),
            };
        }

        private void Run(string title, Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex) when (ex is DomainException or InvalidOperationException)
            {
                throw Failure(title, ex.Message, ex);
            }
        }

        private static InvalidOperationException UnknownAccount(string name) => new($"account '{name}' does not exist");

        private InvalidOperationException Failure(string title, string message, Exception? inner = null)
            => new($"Demo user '{userTitle}', ledger '{source.Name}', '{title}': {message}", inner);
    }
}
