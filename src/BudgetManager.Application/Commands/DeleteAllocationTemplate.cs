using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Security;
using BudgetManager.Domain.Entities;

namespace BudgetManager.Application.Commands;

public record DeleteAllocationTemplateCommand(Guid BudgetId, Guid Id) : IRequest, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources => [Resource.Of<Budget>(BudgetId), Resource.Of<AllocationTemplate>(Id)];
}

public sealed class DeleteAllocationTemplateHandler(IRepository repository) : IRequestHandler<DeleteAllocationTemplateCommand>
{
    public async Task Handle(DeleteAllocationTemplateCommand command, CancellationToken cancellationToken)
        => await repository.DeleteAllocationTemplateAsync(command, cancellationToken);
}
