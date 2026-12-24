namespace BudgetManager.Application.Models;

public record LedgerStatisticsFiltersDTO
{
    public bool IncludeInitialBalance { get; set; }
    public DateTimeOffset? From { get; set; }
    public DateTimeOffset? To { get; set; }
}
