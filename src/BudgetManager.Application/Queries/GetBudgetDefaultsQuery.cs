using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Models;
using BudgetManager.Application.Security;

namespace BudgetManager.Application.Queries;

public record GetBudgetDefaultsQuery() : IRequest<BudgetDefaultsDTO>, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources => [];
}

public sealed class GetBudgetDefaultsHandler(IRepository repository, IPresets presets)
    : IRequestHandler<GetBudgetDefaultsQuery, BudgetDefaultsDTO>
{
    public async Task<BudgetDefaultsDTO> Handle(GetBudgetDefaultsQuery query, CancellationToken cancellationToken)
    {
        var preferences = await repository.GetCurrentUserPreferencesAsync(new GetUserPreferencesQuery(), cancellationToken);
        return await presets.ReadBudgetDefaultsAsync(preferences.Language, cancellationToken);
    }
}
