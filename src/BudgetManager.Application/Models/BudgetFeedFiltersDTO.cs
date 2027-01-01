namespace BudgetManager.Application.Models;

public record BudgetFeedFiltersDTO : FeedItemFiltersDTO
{
    private const int DefaultFeedLimit = 50;

    public int Offset { get; set; }
    public int Limit { get; set; } = DefaultFeedLimit;
}
