using BudgetManager.Domain.Models;

namespace BudgetManager.Application.Models;

public record BudgetFeedDTO(IEnumerable<BudgetFeedDTO.Item> Items, int Total, int Offset, int Limit)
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
        Guid? FundId,
        string? FundName,
        Money Value,
        Money? Received,
        bool IsInitial,
        Guid? PositionId,
        decimal Allocated,
        IEnumerable<FundTransaction> FundTransactions);

    public record FundTransaction(Guid Id, Guid FundId, string FundName, Money Value);
}
