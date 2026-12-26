using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Models;
using BudgetManager.Application.Security;

namespace BudgetManager.Application.Queries;

public record GetLedgerDefaultsQuery() : IRequest<LedgerDefaultsDTO>, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources => [];
}

public sealed class GetLedgerDefaultsHandler(IRepository repository, IPresets presets)
    : IRequestHandler<GetLedgerDefaultsQuery, LedgerDefaultsDTO>
{
    public async Task<LedgerDefaultsDTO> Handle(GetLedgerDefaultsQuery query, CancellationToken cancellationToken)
    {
        var preferences = await repository.GetCurrentUserPreferencesAsync(new GetUserPreferencesQuery(), cancellationToken);
        return await presets.ReadLedgerDefaultsAsync(preferences.Language, cancellationToken);
    }
}
