using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Security;
using BudgetManager.Domain.Entities;

namespace BudgetManager.Application.Commands;

public record MoveAccountCommand(Guid Id, int Sequence) : IRequest, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources => [Resource.Of<Account>(Id)];
}

public sealed class MoveAccountHandler(IRepository repository) : IRequestHandler<MoveAccountCommand>
{
    public async Task Handle(MoveAccountCommand command, CancellationToken cancellationToken)
    => await repository.MoveAccountAsync(command, cancellationToken);
}
