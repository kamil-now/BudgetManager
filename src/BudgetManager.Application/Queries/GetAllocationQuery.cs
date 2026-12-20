using BudgetManager.Application.Models;
using BudgetManager.Application.Security;
using BudgetManager.Application.Validators;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Interfaces;

namespace BudgetManager.Application.Queries;

public record GetAllocationQuery(Guid LedgerId, Guid Id) : IRequest<AllocationDTO>, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources => [Resource.Of<Ledger>(LedgerId), Resource.Of<Allocation>(Id)];
}

public sealed class GetAllocationHandler(IRepository repository) : IRequestHandler<GetAllocationQuery, AllocationDTO>
{
    public async Task<AllocationDTO> Handle(GetAllocationQuery query, CancellationToken cancellationToken)
    {
        var allocation = (await store.GetAsync<Allocation>(
            x => x.Id == query.Id && x.LedgerId == query.LedgerId,
            [x => x.Steps, x => x.Transactions],
            cancellationToken)).SingleOrDefault()
            ?? throw new NotFoundException($"Allocation {query.Id} not found.");

        return new AllocationDTO(
            allocation.Id,
            allocation.Currency,
            allocation.Total,
            allocation.Date,
            allocation.Title,
            allocation.IsInitial,
            AllocationStepDTO.Of(allocation.Steps));
    }
}
