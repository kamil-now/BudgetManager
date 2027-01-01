using BudgetManager.Domain.Models;

namespace BudgetManager.Application.Models;

public record BudgetStatisticsDTO
{
    public required Balance Net { get; init; }
    public required Balance Allocated { get; init; }
    public required Balance Spent { get; init; }
}
