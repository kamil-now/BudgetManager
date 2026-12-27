using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Models;
using BudgetManager.Application.Security;

namespace BudgetManager.Application.Commands;

public record SwitchDemoUserCommand(Guid UserId) : IRequest<CurrentUserDTO>, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources => [Resource.DemoUser(UserId)];
}

public sealed class SwitchDemoUserHandler(IRepository repository) : IRequestHandler<SwitchDemoUserCommand, CurrentUserDTO>
{
    public async Task<CurrentUserDTO> Handle(SwitchDemoUserCommand command, CancellationToken cancellationToken)
        => await repository.SwitchDemoUserAsync(command, cancellationToken);
}
