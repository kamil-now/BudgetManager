namespace BudgetManager.Api.Configuration;

public class DemoRateLimit
{
    public const string SectionName = "DemoRateLimit";
    public const string PolicyName = "demo";

    public int PermitLimit { get; set; }
    public int GlobalPermitLimit { get; set; }
    public int WindowSeconds { get; set; }
}
