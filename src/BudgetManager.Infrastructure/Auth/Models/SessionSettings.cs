namespace BudgetManager.Infrastructure.Auth.Models;

public sealed record SessionSettings(int LifetimeDays)
{
    public const string SectionName = "SessionSettings";

    public SessionSettings() : this(0) { }
}
