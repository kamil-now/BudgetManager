using BudgetManager.Domain.Models;

namespace BudgetManager.Application.Models;

public record BudgetDTO
{
    public required Guid Id { get; init; }
    public required Balance Balance { get; init; }
    public required string Name { get; init; }
    public required Guid? SuccessorId { get; init; }
    public required IEnumerable<FundDTO> Funds { get; init; }
    public required IEnumerable<AccountDTO> Accounts { get; init; }
}
