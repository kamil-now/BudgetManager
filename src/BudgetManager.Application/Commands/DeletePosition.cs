using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Security;
using BudgetManager.Domain.Entities;

namespace BudgetManager.Application.Commands;

public record DeletePositionCommand(Guid Id) : IRequest, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources => [Resource.Of<Position>(Id)];
}

public sealed class DeletePositionHandler(IRepository repository) : IRequestHandler<DeletePositionCommand>
{
    public async Task Handle(DeletePositionCommand command, CancellationToken cancellationToken)
        => await repository.DeletePositionAsync(command, cancellationToken);
}
