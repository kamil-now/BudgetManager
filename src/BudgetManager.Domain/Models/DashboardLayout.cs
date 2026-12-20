namespace BudgetManager.Domain.Models;

/// <summary>
/// Widths are percents of the dashboard, heights percents of their column.
/// </summary>
public sealed record DashboardLayout(IReadOnlyList<DashboardColumn> Columns)
{
    private const int MaxColumns = 3;
    private const int MinPercent = 10;
    private const string AccountsPanel = "accounts";
    private const string BudgetsPanel = "budgets";
    private const string TransactionsPanel = "transactions";
    private static readonly string[] PanelNames = [AccountsPanel, BudgetsPanel, TransactionsPanel];

    public static DashboardLayout Default => new(
    [
        new(25, [new(AccountsPanel, 40), new(BudgetsPanel, 60)]),
        new(75, [new(TransactionsPanel, 100)])
    ]);

    internal void EnsureValid()
    {
        if (Columns.Count == 0 || Columns.Count > MaxColumns)
        {
            throw new DomainException($"Dashboard must have between 1 and {MaxColumns} columns.");
        }

        var names = Columns.SelectMany(x => x.Panels).Select(x => x.Name).ToArray();
        if (names.Length != PanelNames.Length || PanelNames.Except(names).Any())
        {
            throw new DomainException($"Dashboard must show each of the panels {string.Join(", ", PanelNames)} once.");
        }

        EnsureValidShares(Columns.Select(x => x.Width), "Dashboard column widths");
        foreach (var column in Columns)
        {
            EnsureValidShares(column.Panels.Select(x => x.Height), "Dashboard panel heights");
        }
    }

    private static void EnsureValidShares(IEnumerable<int> shares, string name)
    {
        var array = shares.ToArray();
        if (array.Any(x => x < MinPercent) || array.Sum() != 100)
        {
            throw new DomainException($"{name} must each be at least {MinPercent} and add up to 100.");
        }
    }
}

public sealed record DashboardColumn(int Width, IReadOnlyList<DashboardPanel> Panels);

public sealed record DashboardPanel(string Name, int Height);
