using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Models;
using BudgetManager.Application.Security;

namespace BudgetManager.Application.Queries;

public record GetUserPreferencesQuery() : IRequest<CurrentUserPreferencesDTO>, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources => [];
}

public sealed class GetUserPreferencesHandler(IRepository repository)
    : IRequestHandler<GetUserPreferencesQuery, CurrentUserPreferencesDTO>
{
    public async Task<CurrentUserPreferencesDTO> Handle(GetUserPreferencesQuery query, CancellationToken cancellationToken)
        => await repository.GetCurrentUserPreferencesAsync(query, cancellationToken);
}
