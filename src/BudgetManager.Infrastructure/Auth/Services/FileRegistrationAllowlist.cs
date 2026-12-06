using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Validators;
using BudgetManager.Infrastructure.Auth.Models;
using Microsoft.Extensions.Options;

namespace BudgetManager.Infrastructure.Auth.Services;

public class FileRegistrationAllowlist(IOptions<RegistrationSettings> options) : IRegistrationAllowlist
{
    public async Task<bool> IsAllowedAsync(string email, CancellationToken cancellationToken)
    {
        var path = options.Value.AllowedEmailsFile;
        if (path is null)
        {
            return true;
        }
        if (!File.Exists(path))
        {
            return false;
        }

        var lines = await File.ReadAllLinesAsync(path, cancellationToken);
        return lines.Any(x => x.NormalizeEmail() == email);
    }
}
