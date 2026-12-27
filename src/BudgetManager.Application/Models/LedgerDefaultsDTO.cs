namespace BudgetManager.Application.Models;

public record LedgerDefaultsDTO(string Name, IEnumerable<LedgerDefaultsDTO.Budget> Budgets, IEnumerable<string> Accounts)
{
    public record Budget(string Name, IEnumerable<string> Funds);
}
