using System.Security.Cryptography;
using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Mappers;
using BudgetManager.Application.Models;
using BudgetManager.Application.Security;
using BudgetManager.Application.Validators;

namespace BudgetManager.Application.Commands;

public record StartDemoCommand(string Language) : IRequest<SessionDTO>, IAnonymousRequest;

public sealed class StartDemoHandler(IRepository repository, IPresets presets, IPasswordHasher passwordHasher) : IRequestHandler<StartDemoCommand, SessionDTO>
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromHours(24);
    private const int PasswordBytes = 32;

    public async Task<SessionDTO> Handle(StartDemoCommand command, CancellationToken cancellationToken)
    {
        command.Language.EnsureValidLanguage();

        var preset = await presets.ReadDemoUsersAsync(command.Language, cancellationToken);
        var now = DateTimeOffset.UtcNow;
        var unknownPassword = passwordHasher.Hash(Convert.ToBase64String(RandomNumberGenerator.GetBytes(PasswordBytes)));
        var demo = DemoBuilder.Build(preset, command.Language, now, now + Lifetime, unknownPassword);

        return await repository.CreateDemoAsync(demo, cancellationToken);
    }
}
