using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Security;
using BudgetManager.Domain.Entities;

namespace BudgetManager.Application.Commands;

public record MoveBudgetCommand(Guid Id, int Sequence) : IRequest, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources => [Resource.Of<Budget>(Id)];
}

public sealed class MoveBudgetHandler(IRepository repository) : IRequestHandler<MoveBudgetCommand>
{
    public async Task Handle(MoveBudgetCommand command, CancellationToken cancellationToken)
        => await repository.MoveBudgetAsync(command, cancellationToken);
}
