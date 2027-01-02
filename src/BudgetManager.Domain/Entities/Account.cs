using System.Linq.Expressions;
using BudgetManager.Domain.Interfaces;
using BudgetManager.Domain.Models;

namespace BudgetManager.Domain.Entities;

public class Account : SequencedEntity, IAccessControlled<Account>
{
    public required Guid BudgetId { get; init; }
    public string Name { get; internal set; } = null!;

    public bool IsArchived { get; internal set; }
    public bool IsInvestmentAccount { get; internal set; }

    public Budget Budget { get; private set; } = null!;
    public virtual ICollection<AccountTransaction> Transactions { get; private set; } = [];
    public virtual ICollection<Position> Positions { get; private set; } = [];

    public static Expression<Func<Account, Guid>> OwnerSelector => x => x.Budget.OwnerId;

    internal static Account Open(Guid budgetId, string name, Money initialBalance, int sequence)
    {
        var account = new Account { BudgetId = budgetId, Name = name, Sequence = sequence };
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
