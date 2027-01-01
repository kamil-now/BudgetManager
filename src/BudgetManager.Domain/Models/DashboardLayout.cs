namespace BudgetManager.Domain.Models;

/// <summary>
/// Widths are percents of the dashboard, heights percents of their column.
/// </summary>
public sealed record DashboardLayout(IReadOnlyList<DashboardColumn> Columns)
{
    private const int MaxColumns = 3;
    private const int MinPercent = 10;
    private const string InvestmentsPanel = "investments";
    private static readonly string[] PanelNames = ["accounts", "funds", "transactions"];

    internal void EnsureValid()
    {
        if (Columns.Count == 0 || Columns.Count > MaxColumns)
        {
            throw new DomainException($"Dashboard must have between 1 and {MaxColumns} columns.");
        }

        var panels = Columns.SelectMany(x => x.Panels).ToArray();
        var names = panels.Where(x => x.Name != InvestmentsPanel).Select(x => x.Name).ToArray();
        if (names.Length != PanelNames.Length || PanelNames.Except(names).Any())
        {
            throw new DomainException($"Dashboard must show each of the panels {string.Join(", ", PanelNames)} once.");
        }

        var accountIds = panels.Where(x => x.Name == InvestmentsPanel).Select(x => x.AccountId).ToArray();
        if (accountIds.Contains(null) || accountIds.Distinct().Count() != accountIds.Length || panels.Count(x => x.AccountId is not null) != accountIds.Length)
        {
            throw new DomainException($"Dashboard must have one {InvestmentsPanel} panel per account, and no other panel has an account.");
        }

        EnsureValidShares(Columns.Select(x => x.Width), "Dashboard column widths");
        foreach (var column in Columns)
        {
            EnsureValidShares(column.Panels.Select(x => x.Height), "Dashboard panel heights");
        }
    }

    public void EnsureShowsOnlyAccounts(IReadOnlyCollection<Guid> budgetAccountIds)
    {
        if (Columns.SelectMany(x => x.Panels).Any(x => x.AccountId is { } id && !budgetAccountIds.Contains(id)))
        {
            throw new DomainException("Dashboard can only show the investments of an account of its budget.");
        }
    }

    /// <summary>
    /// The layout of a successor budget; <paramref name="accountIds"/> maps the accounts that continue to their successors.
    /// </summary>
    internal DashboardLayout ContinueWith(IReadOnlyDictionary<Guid, Guid> accountIds)
    {
        var columns = Columns.Select(column => column with
        {
            Panels = [.. DropShares(column.Panels, x => x.AccountId is not { } id || accountIds.ContainsKey(id), x => x.Height, (x, height) => x with { Height = height })
                .Select(x => x.AccountId is { } id ? x with { AccountId = accountIds[id] } : x)]
        });

        return new([.. DropShares(columns, x => x.Panels.Count > 0, x => x.Width, (x, width) => x with { Width = width })]);
    }

    // The share of a dropped item goes to the one before it, or to the one after it when it is the first.
    private static List<T> DropShares<T>(IEnumerable<T> items, Func<T, bool> stays, Func<T, int> share, Func<T, int, T> withShare)
    {
        var kept = new List<T>();
        var freed = 0;
        foreach (var item in items)
        {
            if (stays(item))
            {
                kept.Add(withShare(item, share(item) + freed));
                freed = 0;
            }
            else if (kept.Count > 0)
            {
                kept[^1] = withShare(kept[^1], share(kept[^1]) + share(item));
            }
            else
            {
                freed += share(item);
            }
        }
        return kept;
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

public sealed record DashboardPanel(string Name, int Height, Guid? AccountId = null);
