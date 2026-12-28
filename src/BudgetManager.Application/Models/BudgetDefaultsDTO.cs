namespace BudgetManager.Application.Models;

public record BudgetDefaultsDTO(string Name, IEnumerable<string> Funds, IEnumerable<string> Accounts);
