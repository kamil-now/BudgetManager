using BudgetManager.Domain.Enums;

namespace BudgetManager.Domain.Models;

/// <summary>
/// One step of an allocation pipeline: a fixed amount or a percent (<see cref="Value"/>) for a fund.
/// </summary>
public sealed record AllocationRule(Guid FundId, int Sequence, AllocationType Type, decimal Value);
