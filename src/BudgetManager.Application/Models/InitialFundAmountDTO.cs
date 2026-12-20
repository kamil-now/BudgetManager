using BudgetManager.Domain.Models;

namespace BudgetManager.Application.Models;

public record InitialFundAmountDTO(string BudgetName, string FundName, Money Value);
