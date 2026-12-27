using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Security;

namespace BudgetManager.Application.Commands;

public record DeleteExpiredDemosCommand : IRequest, IAnonymousRequest;

public sealed class DeleteExpiredDemosHandler(IRepository repository) : IRequestHandler<DeleteExpiredDemosCommand>
{
    public async Task Handle(DeleteExpiredDemosCommand command, CancellationToken cancellationToken)
        => await repository.DeleteExpiredDemosAsync(cancellationToken);
}
