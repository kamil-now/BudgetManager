using BudgetManager.Application.Models;
using BudgetManager.Application.Security;
using BudgetManager.Application.Services;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Interfaces;

namespace BudgetManager.Application.Queries;

public record GetUserPreferencesQuery() : IRequest<UserPreferencesDTO>, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources => [];
}

public sealed class GetUserPreferencesHandler(ICurrentUserService currentUser, IRepository repository)
    : IRequestHandler<GetUserPreferencesQuery, UserPreferencesDTO>
{
    public async Task<UserPreferencesDTO> Handle(GetUserPreferencesQuery query, CancellationToken cancellationToken)
    {
        var preferences = (await store.GetAsync<User>(currentUser.UserId, cancellationToken)).Preferences;

        return new UserPreferencesDTO(
            preferences.Theme,
            preferences.DateFormat,
            preferences.DefaultCurrency,
            preferences.FavoriteCurrencies,
            preferences.Language,
            preferences.Dashboard);
    }
}
