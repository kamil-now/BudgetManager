namespace BudgetManager.Infrastructure.Auth.Models;

public sealed record RegistrationSettings
{
    public const string SectionName = "Registration";

    public string? AllowedEmailsFile { get; init; }
}
