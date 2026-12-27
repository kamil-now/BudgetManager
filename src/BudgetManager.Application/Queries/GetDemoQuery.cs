using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Models;
using BudgetManager.Application.Security;

namespace BudgetManager.Application.Queries;

public record GetDemoQuery : IRequest<DemoDTO?>, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources => [];
}

public sealed class GetDemoHandler(IRepository repository) : IRequestHandler<GetDemoQuery, DemoDTO?>
{
    public async Task<DemoDTO?> Handle(GetDemoQuery query, CancellationToken cancellationToken)
        => await repository.TryGetCurrentDemoAsync(cancellationToken);
}
