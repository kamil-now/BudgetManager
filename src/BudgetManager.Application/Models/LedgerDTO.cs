using BudgetManager.Domain.Models;

namespace BudgetManager.Application.Models;

public record LedgerDTO
{
    public required Guid Id { get; init; }
    public required Balance Balance { get; init; }
    public required string Name { get; init; }
    public required IEnumerable<BudgetDTO> Budgets { get; init; }
    public required IEnumerable<AccountDTO> Accounts { get; init; }
}
