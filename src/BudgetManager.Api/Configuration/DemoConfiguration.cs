namespace BudgetManager.Api.Configuration;

public class DemoConfiguration
{
    public const string SectionName = "Demo";
    public const string PolicyName = "demo";

    public int PermitLimit { get; set; }
    public int WindowSeconds { get; set; }
    public int CleanupIntervalMinutes { get; set; }
}
