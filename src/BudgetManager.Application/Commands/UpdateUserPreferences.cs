using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Models;
using BudgetManager.Application.Security;
using BudgetManager.Application.Validators;

namespace BudgetManager.Application.Commands;

public record UpdateUserPreferencesCommand(
  string Theme,
  string DateFormat,
  string DefaultCurrency,
  IEnumerable<string> FavoriteCurrencies,
  string Language
) : IRequest, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources => [];
}

public sealed class UpdateUserPreferencesHandler(IRepository repository) : IRequestHandler<UpdateUserPreferencesCommand>
{
    public async Task Handle(UpdateUserPreferencesCommand command, CancellationToken cancellationToken)
    {
        new UserPreferencesDTO(command.Theme, command.DateFormat, command.DefaultCurrency, command.FavoriteCurrencies, command.Language)
            .EnsureValidPreferences();

        await repository.UpdateCurrentUserPreferencesAsync(command, cancellationToken);
    }
}
