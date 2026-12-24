using System.Linq.Expressions;
using BudgetManager.Domain.Interfaces;

namespace BudgetManager.Domain.Entities;

public class FundTransaction : Entity, IAccessControlled<FundTransaction>
{
    public required Guid FundId { get; init; }
    public required decimal Amount { get; init; }
    public required Guid AllocationId { get; init; }

    public Fund Fund { get; private set; } = null!;
    public Allocation Allocation { get; private set; } = null!;

    public static Expression<Func<FundTransaction, Guid>> OwnerSelector => x => x.Fund.Budget.Ledger.OwnerId;

    internal static FundTransaction Allocate(Guid fundId, decimal amount, Allocation source) => new()
    {
        FundId = fundId,
        Amount = amount,
        AllocationId = source.Id
    };
}
