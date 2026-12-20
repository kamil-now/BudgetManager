using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Models;
using BudgetManager.Application.Security;
using BudgetManager.Application.Validators;

namespace BudgetManager.Application.Commands;

public record LoginCommand(string Email, string Password, bool RememberMe = false) : IRequest<SessionDTO>, IAnonymousRequest;

public sealed class LoginHandler(IRepository repository) : IRequestHandler<LoginCommand, SessionDTO>
{
    public async Task<SessionDTO> Handle(LoginCommand command, CancellationToken cancellationToken)
        => await repository.TryLoginAsync(command, cancellationToken) ?? throw new AuthenticationException("Invalid email or password.");
}
