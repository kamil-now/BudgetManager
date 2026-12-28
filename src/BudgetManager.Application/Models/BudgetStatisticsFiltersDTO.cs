namespace BudgetManager.Application.Models;

public record BudgetStatisticsFiltersDTO
{
    public bool IncludeInitialBalance { get; set; }
    public DateTimeOffset? From { get; set; }
    public DateTimeOffset? To { get; set; }
}
