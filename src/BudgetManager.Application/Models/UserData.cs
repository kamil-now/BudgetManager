using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Models;

namespace BudgetManager.Application.Models;

/// <summary>
/// Loaded with the entities: accounts and transactions, budgets and funds, templates and steps of a ledger; both transactions of a transfer and the account of its expense; steps and fund transactions of an allocation.
/// </summary>
public record UserData(
    UserPreferences Preferences,
    IReadOnlyList<Ledger> Ledgers,
    IReadOnlyList<AccountTransfer> Transfers,
    IReadOnlyList<Allocation> Allocations);
