namespace BudgetManager.Application.Models;

public record LedgerDefaultsDTO(string Name, IEnumerable<LedgerDefaultsDTO.Budget> Budgets, IReadOnlyList<string> Accounts)
{
    public record Budget(string Name, IEnumerable<string> Funds);
}
