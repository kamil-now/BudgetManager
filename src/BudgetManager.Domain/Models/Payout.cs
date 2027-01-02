namespace BudgetManager.Domain.Models;

public sealed record Payout(DateTimeOffset Date, decimal Amount);
