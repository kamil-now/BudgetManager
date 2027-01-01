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
                Preferences = UserPreferences.Create("system", preset.DateFormat, preset.Currency, preset.FavoriteCurrencies, language),
            };
            var demoUser = new DemoUser { DemoId = demoId, UserId = userId, Description = source.Description, Sequence = sequence, ExpiresAt = expiresAt };

            var budgets = new List<Budget>();
            var transfers = new List<AccountTransfer>();
            var allocations = new List<Allocation>();
            foreach (var budget in source.Budgets)
            {
                budgets.Add(new BudgetBuilder(preset, source.Title, budget, userId, today, clock, transfers, allocations).Build());
            }

            users.Add(new DemoData.UserData(user, demoUser, budgets, transfers, allocations));
        }
        return new DemoData(users);
    }

    private sealed class Clock(DateTimeOffset start)
    {
        private DateTimeOffset _last = start;

        // a microsecond is the smallest step the database keeps
        public DateTimeOffset Next() => _last = _last.AddMicroseconds(1);
    }

    private sealed class BudgetBuilder(
        DemoUsersPreset preset,
        string userTitle,
        DemoUsersPreset.Budget source,
        Guid ownerId,
        DateTimeOffset today,
        Clock clock,
        List<AccountTransfer> transfers,
        List<Allocation> allocations)
    {
        private Budget _budget = null!;
        private IReadOnlyCollection<Fund> _funds = null!;
        private readonly Dictionary<DemoUsersPreset.Position, Position> _positions = [];

        private sealed record Event(DateTimeOffset Date, string Title, Action Apply);

        public Budget Build()
        {
            Run("setup", Setup);

            // the sort is stable, so within a day the kinds keep this order: money comes in before it is spent
            Event[] events =
            [
                .. Dated(source.Incomes, Income),
                .. Dated(source.Positions, OpenPosition),
                .. source.Positions.SelectMany(position => Dated(position.Payouts, (row, date) => Payout(position, row, date))),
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

            return _budget;
        }

        private void Setup()
        {
            _budget = Budget.Create(
                ownerId,
                source.Name,
                source.Accounts.Select(x => (x.Name, new Money(x.Balance, x.Currency ?? preset.Currency))),
                source.Funds.Select(x => x.Name));
            _funds = [.. _budget.Funds];
            _budget.RestoreInvestmentAccounts(source.Accounts.Where(x => x.InvestmentAccount).Select(x => AccountOf(x.Name).Id).ToHashSet());

            var initial = _budget.AllocateInitialBalances(source.Funds
                .Where(x => x.Balance > 0).Select(x => (x.Name, new Money(x.Balance, preset.Currency))));
            foreach (var allocation in initial)
            {
                Add(allocation);
            }
        }

        private void Archive()
        {
            foreach (var account in source.Accounts.Where(x => x.Archived))
            {
                _budget.UpdateAccount(AccountOf(account.Name), account.Name, true);
            }
        }

        private IEnumerable<Event> Dated<T>(IEnumerable<T> rows, Action<T, DateTimeOffset> apply) where T : DemoUsersPreset.Row
            => rows.SelectMany(row => DatesOf(row).Select(date => new Event(date, row.Title, () => apply(row, date))));

        private IEnumerable<DateTimeOffset> DatesOf(DemoUsersPreset.Row row)
            => DatesOf(row.Title, row.Month, row.Day);

        private IEnumerable<DateTimeOffset> DatesOf(string title, int? month, int day)
        {
            if (day is < 1 or > 31)
            {
                throw Failure(title, $"day {day} is not a day of a month");
            }
            if (month > 0 || month <= -preset.Months)
            {
                throw Failure(title, $"month {month} is outside of the history of {preset.Months} months");
            }

            var currentMonth = today.AddDays(1 - today.Day);
            var offsets = month is { } offsetOfRow ? [offsetOfRow] : Enumerable.Range(1 - preset.Months, preset.Months);
            return offsets
                .Select(offset => currentMonth.AddMonths(offset))
                .Select(first => first.AddDays(Math.Min(day, DateTime.DaysInMonth(first.Year, first.Month)) - 1))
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

        private void OpenPosition(DemoUsersPreset.Position row, DateTimeOffset date)
        {
            if (row.Month is null)
            {
                throw new InvalidOperationException("an investment needs a month");
            }

            // a value dated after the start of the demo is left out, which leaves the investment open
            var value = row.Value;
            DateTimeOffset? valueDate = value is null ? null : DatesOf(row.Title, value.Month, value.Day).Cast<DateTimeOffset?>().SingleOrDefault();
            var position = Position.Restore(
                AccountOf(row.Account),
                FundOf(row.Fund),
                row.Title,
                date,
                MoneyOf(row.Account, row.Amount),
                valueDate is null ? null : value!.Amount,
                valueDate,
                row.Closed && (value is null || valueDate is not null),
                row.TaxPercent,
                [],
                out var allocation);
            position.CreatedAt = clock.Next();
            _positions[row] = position;

            if (position.Result is not null)
            {
                Add(position.Result);
            }
            if (allocation is not null)
            {
                Add(allocation);
            }
        }

        private void Payout(DemoUsersPreset.Position investment, DemoUsersPreset.Payout row, DateTimeOffset date)
        {
            var position = _positions.GetValueOrDefault(investment) ?? throw new InvalidOperationException($"investment '{investment.Title}' is not open yet");
            var transaction = AccountTransaction.Create(position.Account, MoneyOf(investment.Account, row.Amount), date, row.Title, position: position);
            Add(transaction);
            Add(Allocation.CreateForIncome(transaction, [RemainderStep(investment.Fund, 0)], _funds));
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
                Add(Allocation.Create(_budget.Id, sell, date, row.Title, [FixedStep(row.Fund, -row.Sell, 0)], _funds));
                Add(Allocation.Create(_budget.Id, buy, date, row.Title, [RemainderStep(row.Fund, 0)], _funds));
            }
        }

        private void Move(DemoUsersPreset.Move row, DateTimeOffset date)
            => Add(Allocation.Create(
                _budget.Id,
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
            => _budget.Accounts.SingleOrDefault(x => x.Name == name) ?? throw UnknownAccount(name);

        private Fund FundOf(string name)
            => _funds.SingleOrDefault(x => x.Name == name) ?? throw new InvalidOperationException($"fund '{name}' does not exist");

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
            => new($"Demo user '{userTitle}', budget '{source.Name}', '{title}': {message}", inner);
    }
}
