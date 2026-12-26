namespace BudgetManager.Api.Configuration;

public class LogoutRateLimit
{
    public const string SectionName = "LogoutRateLimit";
    public const string PolicyName = "logout";

    public int PermitLimit { get; set; }
    public int WindowSeconds { get; set; }
}
