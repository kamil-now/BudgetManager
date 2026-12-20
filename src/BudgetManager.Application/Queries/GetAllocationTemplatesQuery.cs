using BudgetManager.Application.Models;
using BudgetManager.Application.Security;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Interfaces;
using BudgetManager.Domain.Models;

namespace BudgetManager.Application.Queries;

public record GetAllocationTemplatesQuery(Guid LedgerId) : IRequest<IEnumerable<LedgerAllocationTemplateDTO>>, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources => [Resource.Of<Ledger>(LedgerId)];
}

public sealed class GetAllocationTemplatesHandler(IRepository repository)
    : IRequestHandler<GetAllocationTemplatesQuery, IEnumerable<LedgerAllocationTemplateDTO>>
{
    public async Task<IEnumerable<LedgerAllocationTemplateDTO>> Handle(GetAllocationTemplatesQuery query, CancellationToken cancellationToken)
    {
        var templates = await store.GetAsync<AllocationTemplate>(x => x.LedgerId == query.LedgerId, [x => x.Steps], cancellationToken);
        var fundNames = (await store.GetAsync<Fund>(x => x.Budget.LedgerId == query.LedgerId, cancellationToken)).ToDictionary(x => x.Id, x => x.Name);

        return [.. templates
            .OrderBy(x => x.Name)
            .Select(template => new LedgerAllocationTemplateDTO(
                template.Id,
                template.Name,
                AllocationPipeline.MinimumOf(template.Steps.Select(x => x.ToStep())),
                [.. template.Steps
                    .OrderBy(x => x.Sequence)
                    .Select(x => new LedgerAllocationTemplateDTO.Step(x.FundId, fundNames[x.FundId], x.Sequence, x.Type, x.Value))]))];
    }
}
