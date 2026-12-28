using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Models;

namespace BudgetManager.Application.Models;

/// <summary>
/// Loaded with the entities: accounts and transactions, funds, templates and steps of a budget; both transactions of a transfer and the account of its expense; steps and fund transactions of an allocation.
/// </summary>
public record UserData(
    UserPreferences Preferences,
    IReadOnlyList<Budget> Budgets,
    IReadOnlyList<AccountTransfer> Transfers,
    IReadOnlyList<Allocation> Allocations);
