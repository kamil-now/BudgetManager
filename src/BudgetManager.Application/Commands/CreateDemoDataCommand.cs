using BudgetManager.Application.Security;

namespace BudgetManager.Application.Commands;

/// <summary>
/// Creates the demo ledgers of the current user: "Personal" and "Business", three budgets each, about five months of EUR history ending today.
/// </summary>
public record CreateDemoDataCommand : IRequest, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources => [];
}
