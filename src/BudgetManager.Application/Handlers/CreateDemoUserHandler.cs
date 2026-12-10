using BudgetManager.Application.Commands;
using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Models;
using BudgetManager.Application.Services;
using BudgetManager.Domain;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Interfaces;

namespace BudgetManager.Application.Handlers;

public sealed class CreateDemoUserHandler(
    IMediator mediator,
    IEntityStore store,
    IExpiredDemoUserReader expiredUsers,
    ICurrentUserService currentUser,
    IPasswordHasher passwordHasher,
    ISessionTokenGenerator sessionTokens) : IRequestHandler<CreateDemoUserCommand, SessionDTO>
{
    public async Task<SessionDTO> Handle(CreateDemoUserCommand command, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var expiresAt = now + TimeSpan.FromHours(Constants.DemoUserLifetimeHours);

        try
        {
            return await store.RunInTransactionAsync(async () =>
            {
                var expired = await expiredUsers.ReadIdsAsync(now.AddHours(-Constants.DemoUserLifetimeHours), Constants.DemoCleanupBatchSize, cancellationToken);
                foreach (var userId in expired)
                {
                    await store.DeleteUserAsync(userId, cancellationToken);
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
                    ExpiresAt = expiresAt,
                    Persistent = true,
                }, cancellationToken);
                await store.SaveChangesAsync(cancellationToken);

                // the seeding commands run as the new user
                currentUser.SignInAs(user.Id);
                await mediator.Send(new CreateDemoDataCommand(), cancellationToken);

                return new SessionDTO(token, expiresAt, user.Id, CurrentUserDTO.Of(user));
            }, cancellationToken);
        }
        catch
        {
            currentUser.SignOut();
            throw;
        }
    }
}
