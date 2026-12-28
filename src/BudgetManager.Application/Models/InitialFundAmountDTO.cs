using BudgetManager.Domain.Models;

namespace BudgetManager.Application.Models;

public record InitialFundAmountDTO(string FundName, Money Value);
