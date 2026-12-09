using BudgetManager.Application.Commands;
using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Models;
using BudgetManager.Domain;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Interfaces;

namespace BudgetManager.Application.Handlers;

public sealed class CreateDemoUserHandler(IEntityStore store, IPasswordHasher passwordHasher, ISessionTokenGenerator sessionTokens)
    : IRequestHandler<CreateDemoUserCommand, SessionDTO>
{
    public async Task<SessionDTO> Handle(CreateDemoUserCommand command, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var lifetime = TimeSpan.FromHours(Constants.DemoUserLifetimeHours);

        var expired = await store.GetAsync<User>(x => x.Email.EndsWith(Constants.DemoEmailSuffix) && x.CreatedAt <= now - lifetime, cancellationToken);
        foreach (var userId in expired.Select(x => x.Id).ToList())
        {
            await store.RunInTransactionAsync(() => store.DeleteUserAsync(userId, cancellationToken), cancellationToken);
        }

        var user = await store.CreateAsync(new User
        {
            Name = Constants.DemoUserName,
            Email = $"{Guid.NewGuid():N}{Constants.DemoEmailSuffix}",
            // nobody knows it; a real hash keeps a login attempt with the shown email a plain 401
            HashedPassword = passwordHasher.Hash(Guid.NewGuid().ToString("N")),
            CreatedAt = now,
        }, cancellationToken);
        var token = sessionTokens.Generate();
        await store.CreateAsync(new Session
        {
            UserId = user.Id,
            TokenHash = sessionTokens.Hash(token),
            ExpiresAt = now + lifetime,
            Persistent = true,
        }, cancellationToken);
        await store.SaveChangesAsync(cancellationToken);

        return new SessionDTO(token, now + lifetime, user.Id, CurrentUserDTO.Of(user));
    }
}
