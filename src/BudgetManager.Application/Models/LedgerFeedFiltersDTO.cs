namespace BudgetManager.Application.Models;

public record LedgerFeedFiltersDTO
{
    private const int DefaultFeedLimit = 50;

    public DateTimeOffset? From { get; set; }
    public DateTimeOffset? To { get; set; }
    public FeedItemType[]? Types { get; set; }
    public string? Search { get; set; }
    public Guid? AccountId { get; set; }
    public Guid? BudgetId { get; set; }
    public Guid? FundId { get; set; }
    public int Offset { get; set; }
    public int Limit { get; set; } = DefaultFeedLimit;
}
