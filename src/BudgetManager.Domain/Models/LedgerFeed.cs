using BudgetManager.Domain.Enums;

namespace BudgetManager.Domain.Models;

public record LedgerFeed(IReadOnlyList<LedgerFeed.Item> Items, int Total)
{
    public record Item(
        Guid Id,
        FeedItemType Type,
        DateTimeOffset Date,
        string? Title,
        Guid? AccountId,
        string? AccountName,
        Guid? TargetAccountId,
        string? TargetAccountName,
        Guid? BudgetId,
        string? BudgetName,
        Guid? FundId,
        string? FundName,
        Money Value,
        Money? Received,
        bool IsInitialBalance,
        IReadOnlyList<Allocation> Allocations);

    public record Allocation(Guid Id, Guid FundId, string FundName, Guid BudgetId, string BudgetName, Money Amount);
}
