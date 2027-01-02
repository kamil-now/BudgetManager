using BudgetManager.Domain.Models;

namespace BudgetManager.Application.Models;

/// <summary>
/// <see cref="Received"/> is set only for a currency exchange, <see cref="TargetAccountId"/> only for a transfer or an exchange; <see cref="Steps"/> is empty for everything but an income.
/// </summary>
public record AccountTransactionDTO(
    Guid Id,
    Guid AccountId,
    Money Value,
    Money? Received,
    DateTimeOffset Date,
    Guid? TargetAccountId,
    string? Title,
    IReadOnlyList<AllocationStepDTO> Steps,
    Guid? FundId = null,
    Guid? PositionId = null);
