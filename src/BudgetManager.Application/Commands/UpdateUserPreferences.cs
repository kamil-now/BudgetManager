using BudgetManager.Application.Models;
using BudgetManager.Application.Security;
using BudgetManager.Application.Services;
using BudgetManager.Application.Validators;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Interfaces;
using BudgetManager.Domain.Models;

namespace BudgetManager.Application.Commands;

public record UpdateUserPreferencesCommand(
  string Theme,
  string DateFormat,
  string DefaultCurrency,
  IEnumerable<string> FavoriteCurrencies,
  string Language,
  DashboardLayout Dashboard
) : IRequest, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources => [];
}

public sealed class UpdateUserPreferencesHandler(ICurrentUserService currentUser, IRepository repository) : IRequestHandler<UpdateUserPreferencesCommand>
{
    public async Task Handle(UpdateUserPreferencesCommand command, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId;

        var preferences = new UserPreferencesDTO(command.Theme, command.DateFormat, command.DefaultCurrency, command.FavoriteCurrencies, command.Language, command.Dashboard)
            .EnsureValidPreferences()
            .ToPreferences();

        var user = await store.GetAsync<User>(userId, cancellationToken);

        user.Preferences = preferences;

        await store.SaveChangesAsync(cancellationToken);
    }
}
