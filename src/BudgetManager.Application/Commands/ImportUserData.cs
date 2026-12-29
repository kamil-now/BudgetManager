using System.Text.Json;
using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Mappers;
using BudgetManager.Application.Models;
using BudgetManager.Application.Security;
using BudgetManager.Application.Services;
using BudgetManager.Application.Validators;

namespace BudgetManager.Application.Commands;

/// <summary>
/// <paramref name="Data"/> stays raw because <paramref name="FormatVersion"/> decides how it is read. Every released version stays readable.
/// </summary>
public record ImportUserDataCommand(int FormatVersion, JsonElement Data) : IRequest, IRequiresAccess, IBlockDemoUser
{
    IEnumerable<Resource> IRequiresAccess.Resources => [];
}

public sealed class ImportUserDataHandler(IRepository repository, ICurrentUserService currentUser) : IRequestHandler<ImportUserDataCommand>
{
    public async Task Handle(ImportUserDataCommand command, CancellationToken cancellationToken)
    {
        var data = command.FormatVersion switch
        {
            1 => UserDataV2DTO.From(Read<UserDataDTO>(command.Data)),
            2 => Read<UserDataV2DTO>(command.Data),
            _ => throw new ValidationException($"File format version {command.FormatVersion} is not supported.")
        };
        data.EnsureValid();
        var userData = UserDataImportMapper.ToUserData(currentUser.UserId, data);

        await repository.ImportCurrentUserDataAsync(userData, cancellationToken);
    }

    private static T Read<T>(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            throw new ValidationException("The file is not valid at $.");
        }

        T data;
        try
        {
            data = element.Deserialize<T>(UserDataFileDTO.JsonOptions)!;
        }
        catch (JsonException ex)
        {
            throw new ValidationException($"The file is not valid at {ex.Path}.");
        }

        if (FindNullItem(element) is { } path)
        {
            throw new ValidationException($"The file is not valid at ${path}.");
        }
        return data;
    }

    private static string? FindNullItem(JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                {
                    if (FindNullItem(property.Value) is { } path)
                    {
                        return $".{property.Name}{path}";
                    }
                }
                break;

            case JsonValueKind.Array:
                foreach (var (index, item) in element.EnumerateArray().Index())
                {
                    if (item.ValueKind == JsonValueKind.Null)
                    {
                        return $"[{index}]";
                    }
                    if (FindNullItem(item) is { } path)
                    {
                        return $"[{index}]{path}";
                    }
                }
                break;
        }

        return null;
    }
}
