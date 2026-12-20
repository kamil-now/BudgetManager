using BudgetManager.Domain.Enums;

namespace BudgetManager.Domain.Models;

public sealed record Step(Guid FundId, int Sequence, AllocationStepType Type, decimal? Value);
