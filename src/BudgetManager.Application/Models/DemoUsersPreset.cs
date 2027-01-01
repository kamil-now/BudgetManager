namespace BudgetManager.Application.Models;

public sealed record DemoUsersPreset
{
    public required string Currency { get; init; }
    public required IEnumerable<string> FavoriteCurrencies { get; init; }
    public required string DateFormat { get; init; }
    public required int Months { get; init; }
    public required IEnumerable<User> Users { get; init; }

    public sealed record User
    {
        public required string Title { get; init; }
        public required string Description { get; init; }
        public required IEnumerable<Budget> Budgets { get; init; }
    }

    public sealed record Budget
    {
        public required string Name { get; init; }
        public required IEnumerable<Account> Accounts { get; init; }
        public required IEnumerable<Fund> Funds { get; init; }
        public IEnumerable<Income> Incomes { get; init; } = [];
        public IEnumerable<Expense> Expenses { get; init; } = [];
        public IEnumerable<Transfer> Transfers { get; init; } = [];
        public IEnumerable<Exchange> Exchanges { get; init; } = [];
        public IEnumerable<Move> Moves { get; init; } = [];
        public IEnumerable<Position> Positions { get; init; } = [];
    }

    public sealed record Account
    {
        public required string Name { get; init; }
        public string? Currency { get; init; }
        public required decimal Balance { get; init; }
        public bool Archived { get; init; }
        public bool InvestmentAccount { get; init; }
    }

    public sealed record Fund
    {
        public required string Name { get; init; }
        public required decimal Balance { get; init; }
    }

    public abstract record Row
    {
        public int? Month { get; init; }
        public required int Day { get; init; }
        public required string Title { get; init; }
    }

    public sealed record Income : Row
    {
        public required decimal Amount { get; init; }
        public required string Account { get; init; }
        public Dictionary<string, decimal> Split { get; init; } = [];
        public string? Rest { get; init; }
    }

    public sealed record Expense : Row
    {
        public required decimal Amount { get; init; }
        public required string Account { get; init; }
        public string? Fund { get; init; }
    }

    public sealed record Transfer : Row
    {
        public required decimal Amount { get; init; }
        public required string From { get; init; }
        public required string To { get; init; }
    }

    public sealed record Exchange : Row
    {
        public required string From { get; init; }
        public required decimal Sell { get; init; }
        public required string To { get; init; }
        public required decimal Buy { get; init; }
        public string? Fund { get; init; }
    }

    public sealed record Move : Row
    {
        public required decimal Amount { get; init; }
        public required string From { get; init; }
        public required string To { get; init; }
    }

    /// <summary>
    /// The title is the name of the investment and the date the day it was opened.
    /// </summary>
    public sealed record Position : Row
    {
        public required decimal Amount { get; init; }
        public required string Account { get; init; }
        public required string Fund { get; init; }
        public decimal? TaxPercent { get; init; }
        public Valuation? Value { get; init; }
        public bool Closed { get; init; }
        public IEnumerable<Payout> Payouts { get; init; } = [];
    }

    /// <summary>
    /// The last update of the value, or the closing value and date of a closed investment.
    /// </summary>
    public sealed record Valuation
    {
        public required int Month { get; init; }
        public required int Day { get; init; }
        public required decimal Amount { get; init; }
    }

    public sealed record Payout : Row
    {
        public required decimal Amount { get; init; }
    }
}
