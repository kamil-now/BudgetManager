using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Models;
using BudgetManager.Application.Security;
using BudgetManager.Domain.Entities;

namespace BudgetManager.Application.Queries;

public record GetAllocationQuery(Guid BudgetId, Guid Id) : IRequest<AllocationDTO>, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources => [Resource.Of<Budget>(BudgetId), Resource.Of<Allocation>(Id)];
}

public sealed class GetAllocationHandler(IRepository repository) : IRequestHandler<GetAllocationQuery, AllocationDTO>
{
    public async Task<AllocationDTO> Handle(GetAllocationQuery query, CancellationToken cancellationToken)
        => await repository.GetAllocationAsync(query, cancellationToken);
}
