using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Models;
using BudgetManager.Application.Security;

namespace BudgetManager.Application.Queries;

public record GetUserPreferencesQuery() : IRequest<UserPreferencesDTO>, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources => [];
}

public sealed class GetUserPreferencesHandler(IRepository repository)
    : IRequestHandler<GetUserPreferencesQuery, UserPreferencesDTO>
{
    public async Task<UserPreferencesDTO> Handle(GetUserPreferencesQuery query, CancellationToken cancellationToken)
        => await repository.GetCurrentUserPreferencesAsync(query, cancellationToken);
}
