namespace BudgetManager.Application.Models;

public record UpdateFundDTO(Guid? Id, string Name, bool IsArchived = false);
