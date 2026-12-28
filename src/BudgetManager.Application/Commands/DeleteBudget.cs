using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Security;
using BudgetManager.Domain.Entities;

namespace BudgetManager.Application.Commands;

public record DeleteBudgetCommand(Guid Id) : IRequest, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources => [Resource.Of<Budget>(Id)];
}

public sealed class DeleteBudgetHandler(IRepository repository) : IRequestHandler<DeleteBudgetCommand>
{
    public async Task Handle(DeleteBudgetCommand command, CancellationToken cancellationToken)
        => await repository.DeleteBudgetAsync(command, cancellationToken);
}
