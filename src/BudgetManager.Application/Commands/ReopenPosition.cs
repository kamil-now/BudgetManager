using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Security;
using BudgetManager.Domain.Entities;

namespace BudgetManager.Application.Commands;

public record ReopenPositionCommand(Guid Id) : IRequest, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources => [Resource.Of<Position>(Id)];
}

public sealed class ReopenPositionHandler(IRepository repository) : IRequestHandler<ReopenPositionCommand>
{
    public async Task Handle(ReopenPositionCommand command, CancellationToken cancellationToken)
        => await repository.ReopenPositionAsync(command, cancellationToken);
}
