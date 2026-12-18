using System.Linq.Expressions;
using BudgetManager.Domain.Interfaces;
using BudgetManager.Domain.Models;

namespace BudgetManager.Domain.Entities;

public class FundTransaction : Entity, IAccessControlled<FundTransaction>
{
    public required Guid FundId { get; set; }
    public required Money Value { get; set; }
    public DateTimeOffset Date { get; set; }
    public required Guid AllocationId { get; set; }

    public Fund Fund { get; set; } = null!;
    public Allocation Allocation { get; set; } = null!;

    public static Expression<Func<FundTransaction, Guid>> OwnerId => x => x.Fund.Budget.Ledger.OwnerId;

    public static FundTransaction Allocate(Guid fundId, Money value, Allocation source) => new()
    {
        FundId = fundId,
        Value = value,
        Date = source.Date,
        AllocationId = source.Id
    };
}
