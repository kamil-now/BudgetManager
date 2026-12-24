using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Security;
using BudgetManager.Application.Validators;

namespace BudgetManager.Application.Commands;

public record DeleteUserCommand(string Password) : IRequest, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources => [];
}

public sealed class DeleteUserHandler(IRepository repository) : IRequestHandler<DeleteUserCommand>
{
    public async Task Handle(DeleteUserCommand command, CancellationToken cancellationToken)
    {
        command.Password.EnsureNotEmpty();

        await repository.DeleteCurrentUserAsync(command, cancellationToken);
    }
}
