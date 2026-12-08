namespace BudgetManager.Api.Configuration;

public class LogoutRateLimit
{
    public const string SectionName = "LogoutRateLimit";
    public const string PolicyName = "logout";

    public int PermitLimit { get; set; } = 60;
    public int WindowSeconds { get; set; } = 60;
}
