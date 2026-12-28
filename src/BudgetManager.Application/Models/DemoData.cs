using BudgetManager.Domain.Entities;

namespace BudgetManager.Application.Models;

public sealed record DemoData(IEnumerable<DemoData.UserData> Users)
{
    public sealed record UserData(
        User User,
        DemoUser Demo,
        IEnumerable<Budget> Budgets,
        IEnumerable<AccountTransfer> Transfers,
        IEnumerable<Allocation> Allocations);
}
