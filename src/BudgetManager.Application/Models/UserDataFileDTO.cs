using System.Text.Json;
using System.Text.Json.Serialization;

namespace BudgetManager.Application.Models;

public sealed record UserDataFileDTO(int FormatVersion, DateTimeOffset ExportedAt, UserDataFileDTO.UserInfo User, UserDataV2DTO Data)
{
    /// <summary>
    /// The file's own options, so a change of the API's JSON settings cannot change the file.
    /// </summary>
    public static JsonSerializerOptions JsonOptions { get; } = new(JsonSerializerOptions.Strict)
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) }
    };

    public sealed record UserInfo(string? Name, string Email);
}
