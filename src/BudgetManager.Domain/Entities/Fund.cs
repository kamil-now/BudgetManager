using System.Linq.Expressions;
using BudgetManager.Domain.Interfaces;

namespace BudgetManager.Domain.Entities;

public class Fund : SequencedEntity, IAccessControlled<Fund>
{
    public Guid BudgetId { get; internal set; }
    public string Name { get; internal set; } = null!;

    public bool IsArchived { get; internal set; }

    public Budget Budget { get; internal set; } = null!;

    public virtual ICollection<FundTransaction> Transactions { get; private set; } = [];

    public virtual ICollection<AllocationTemplateStep> AllocationTemplateSteps { get; private set; } = [];

    public virtual ICollection<AllocationStep> AllocationSteps { get; private set; } = [];

    public virtual ICollection<AccountTransaction> Expenses { get; private set; } = [];

    public static Expression<Func<Fund, Guid>> OwnerSelector => x => x.Budget.Ledger.OwnerId;

    internal void EnsureNotArchived()
    {
        if (IsArchived)
        {
            throw new DomainException("This operation is not allowed on an archived fund.");
        }
    }

    public void EnsureDeletable()
    {
        if (AllocationTemplateSteps.Count > 0)
        {
            throw new DomainException("A fund used by an allocation template cannot be deleted, archive it instead.");
        }
        if (AllocationSteps.Count > 0)
        {
            throw new DomainException("A fund used by an allocation cannot be deleted, archive it instead.");
        }
        if (Expenses.Count > 0)
        {
            throw new DomainException("A fund used by an expense cannot be deleted, archive it instead.");
        }
    }
}
