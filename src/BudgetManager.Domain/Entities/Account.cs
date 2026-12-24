using System.Linq.Expressions;
using BudgetManager.Domain.Interfaces;
using BudgetManager.Domain.Models;

namespace BudgetManager.Domain.Entities;

public class Account : SequencedEntity, IAccessControlled<Account>
{
    public required Guid LedgerId { get; init; }
    public string Name { get; internal set; } = null!;

    public bool IsArchived { get; internal set; }

    public Ledger Ledger { get; private set; } = null!;
    public virtual ICollection<AccountTransaction> Transactions { get; private set; } = [];

    public static Expression<Func<Account, Guid>> OwnerSelector => x => x.Ledger.OwnerId;

    internal static Account Open(Guid ledgerId, string name, Money initialBalance, int sequence)
    {
        var account = new Account { LedgerId = ledgerId, Name = name, Sequence = sequence };
        account.Transactions.Add(AccountTransaction.CreateInitialBalance(account.Id, initialBalance));
        return account;
    }

    internal void EnsureNotArchived()
    {
        if (IsArchived)
        {
            throw new DomainException("This operation is not allowed on an archived account.");
        }
    }
}
