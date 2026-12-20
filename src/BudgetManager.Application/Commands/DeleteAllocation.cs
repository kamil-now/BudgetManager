using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Security;
using BudgetManager.Domain.Entities;

namespace BudgetManager.Application.Commands;

public record DeleteAllocationCommand(Guid LedgerId, Guid Id) : IRequest, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources => [Resource.Of<Ledger>(LedgerId), Resource.Of<Allocation>(Id)];
}

public sealed class DeleteAllocationHandler(IRepository repository) : IRequestHandler<DeleteAllocationCommand>
{
    public async Task Handle(DeleteAllocationCommand command, CancellationToken cancellationToken)
        => await repository.DeleteAllocationAsync(command, cancellationToken);
}
