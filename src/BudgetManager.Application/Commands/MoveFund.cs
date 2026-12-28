using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Security;
using BudgetManager.Domain.Entities;

namespace BudgetManager.Application.Commands;

public record MoveFundCommand(Guid Id, int Sequence) : IRequest, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources => [Resource.Of<Fund>(Id)];
}

public sealed class MoveFundHandler(IRepository repository) : IRequestHandler<MoveFundCommand>
{
    public async Task Handle(MoveFundCommand command, CancellationToken cancellationToken)
        => await repository.MoveFundAsync(command, cancellationToken);
}
