namespace BudgetManager.Api.Configuration;

public class DemoRateLimit
{
    public const string SectionName = "DemoRateLimit";
    public const string PolicyName = "demo";

    public int PermitLimit { get; set; } = 10;
    public int GlobalPermitLimit { get; set; } = 100;
    public int WindowSeconds { get; set; } = 3600;
}
