namespace BudgetManager.Application.Models;

public record SuccessorFundDTO(string Name, Guid? ContinuedFundId = null) : CreateFundDTO(Name);
