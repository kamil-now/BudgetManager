using System.Collections;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Models;
using Microsoft.Extensions.Options;

namespace BudgetManager.Infrastructure.Presets;

public class JsonPresets(IOptions<PresetsSettings> options) : IPresets
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerOptions.Strict)
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { RefuseNullItems } },
    };

    public async Task<LedgerDefaultsDTO> ReadLedgerDefaultsAsync(string language, CancellationToken cancellationToken)
    {
        var folder = options.Value.Path
            ?? throw new InvalidOperationException($"{PresetsSettings.SectionName}:Path is not set");
        var file = Path.Combine(folder, $"new-ledger.{language}.json");
        if (!File.Exists(file))
        {
            throw new InvalidOperationException($"Preset file '{file}' does not exist");
        }

        await using var stream = File.OpenRead(file);
        try
        {
            return await JsonSerializer.DeserializeAsync<LedgerDefaultsDTO>(stream, JsonOptions, cancellationToken)
                ?? throw new InvalidOperationException($"Preset file '{file}' is empty");
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException($"Preset file '{file}' is invalid at {ex.Path}: {ex.Message}", ex);
        }
    }

    private static void RefuseNullItems(JsonTypeInfo typeInfo)
    {
        if (typeInfo.Kind != JsonTypeInfoKind.Enumerable)
        {
            return;
        }

        typeInfo.OnDeserialized = list =>
        {
            if (((IEnumerable)list).Cast<object?>().Any(x => x is null))
            {
                throw new JsonException("An item is null.");
            }
        };
    }
}
