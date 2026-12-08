using BudgetManager.Application.Commands;
using BudgetManager.Application.Interfaces;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Interfaces;

namespace BudgetManager.Application.Handlers;

public sealed class LogoutHandler(IEntityStore store, ISessionTokenGenerator sessionTokens) : IRequestHandler<LogoutCommand>
{
    public async Task Handle(LogoutCommand command, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(command.SessionToken))
        {
            return;
        }

        var hash = sessionTokens.Hash(command.SessionToken);
        var session = (await store.GetAsync<Session>(x => x.TokenHash == hash, cancellationToken)).SingleOrDefault();
        if (session == null)
        {
            return;
        }

        await store.DeleteAsync<Session>(session.Id, cancellationToken);
        await store.SaveChangesAsync(cancellationToken);
    }
}
