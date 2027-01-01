namespace BudgetManager.Application.Models;

public record FeedItemFiltersDTO
{
    public DateTimeOffset? From { get; set; }
    public DateTimeOffset? To { get; set; }
    public FeedItemType[]? Types { get; set; }
    public string? Search { get; set; }
    public Guid? AccountId { get; set; }
    public Guid? FundId { get; set; }
}
