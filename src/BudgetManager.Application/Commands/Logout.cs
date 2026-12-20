using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Security;
using BudgetManager.Application.Validators;

namespace BudgetManager.Application.Commands;

public record LogoutCommand(string SessionToken) : IRequest, IAnonymousRequest;

public sealed class LogoutHandler(IRepository repository) : IRequestHandler<LogoutCommand>
{
    public async Task Handle(LogoutCommand command, CancellationToken cancellationToken)
    {
        command.SessionToken.EnsureNotEmpty();

        await repository.LogoutAsync(command, cancellationToken);
    }
}
