using System.Linq.Expressions;
using BudgetManager.Domain.Interfaces;

namespace BudgetManager.Domain.Entities;

public class Account : Entity, IAccessControlled<Account>
{
    public required Guid LedgerId { get; set; }
    public required string Name { get; set; }

    public bool IsArchived { get; set; }

    public int Sequence { get; set; }

    public Ledger Ledger { get; set; } = null!;
    public virtual ICollection<AccountTransaction> Transactions { get; set; } = [];

    public static Expression<Func<Account, Guid>> OwnerId => x => x.Ledger.OwnerId;
}
