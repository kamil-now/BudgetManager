namespace BudgetManager.Infrastructure.Presets;

public sealed record PresetsSettings
{
    public const string SectionName = "Presets";

    public string? Path { get; init; }
}
