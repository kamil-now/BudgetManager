using BudgetManager.Domain.Models;

namespace BudgetManager.Application.Models;

public record BudgetListItemDTO
{
    public required Guid Id { get; init; }
    public required string Name { get; init; }
    public required Guid? SuccessorId { get; init; }
    public required Balance Balance { get; init; }
}
