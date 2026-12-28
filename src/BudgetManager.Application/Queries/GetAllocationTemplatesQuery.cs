using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Models;
using BudgetManager.Application.Security;
using BudgetManager.Domain.Entities;

namespace BudgetManager.Application.Queries;

public record GetAllocationTemplatesQuery(Guid BudgetId) : IRequest<IEnumerable<AllocationTemplateDTO>>, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources => [Resource.Of<Budget>(BudgetId)];
}

public sealed class GetAllocationTemplatesHandler(IRepository repository)
    : IRequestHandler<GetAllocationTemplatesQuery, IEnumerable<AllocationTemplateDTO>>
{
    public async Task<IEnumerable<AllocationTemplateDTO>> Handle(GetAllocationTemplatesQuery query, CancellationToken cancellationToken)
        => await repository.GetAllocationTemplatesAsync(query, cancellationToken);
}
