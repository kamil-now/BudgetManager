using System.Linq.Expressions;
using BudgetManager.Domain.Interfaces;

namespace BudgetManager.Domain.Entities;

public class Fund : SequencedEntity, IAccessControlled<Fund>
{
    public required Guid BudgetId { get; init; }
    public string Name { get; internal set; } = null!;

    public bool IsArchived { get; internal set; }

    public Budget Budget { get; private set; } = null!;

    public virtual ICollection<FundTransaction> Transactions { get; private set; } = [];

    public virtual ICollection<AllocationTemplateStep> AllocationTemplateSteps { get; private set; } = [];

    public virtual ICollection<AllocationStep> AllocationSteps { get; private set; } = [];

    public virtual ICollection<AccountTransaction> Expenses { get; private set; } = [];

    public virtual ICollection<Position> Positions { get; private set; } = [];

    public static Expression<Func<Fund, Guid>> OwnerSelector => x => x.Budget.OwnerId;

    internal static Fund Create(Guid budgetId, string name, int sequence) => new() { BudgetId = budgetId, Name = name, Sequence = sequence };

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
        if (Positions.Count > 0)
        {
            throw new DomainException("A fund used by an investment cannot be deleted, archive it instead.");
        }
    }
}
