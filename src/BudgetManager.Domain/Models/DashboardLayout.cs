namespace BudgetManager.Domain.Models;

/// <summary>
/// How the dashboard panels are arranged: columns from left to right, each a stack of panels from top to bottom.
/// Widths are percents of the dashboard, heights percents of their column.
/// </summary>
public sealed record DashboardLayout(IReadOnlyList<DashboardColumn> Columns)
{
    public static DashboardLayout Default => new(
    [
        new(25, [new(Constants.AccountsPanel, 40), new(Constants.BudgetsPanel, 60)]),
        new(75, [new(Constants.TransactionsPanel, 100)])
    ]);
}

public sealed record DashboardColumn(int Width, IReadOnlyList<DashboardPanel> Panels);

public sealed record DashboardPanel(string Name, int Height);
