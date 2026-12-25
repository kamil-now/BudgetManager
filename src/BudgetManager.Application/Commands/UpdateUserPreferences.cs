using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Models;
using BudgetManager.Application.Security;
using BudgetManager.Application.Validators;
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

public sealed class UpdateUserPreferencesHandler(IRepository repository) : IRequestHandler<UpdateUserPreferencesCommand>
{
    public async Task Handle(UpdateUserPreferencesCommand command, CancellationToken cancellationToken)
    {
        new UserPreferencesDTO(command.Theme, command.DateFormat, command.DefaultCurrency, command.FavoriteCurrencies, command.Language, command.Dashboard)
            .EnsureValidPreferences();

        await repository.UpdateCurrentUserPreferencesAsync(command, cancellationToken);
    }
}
