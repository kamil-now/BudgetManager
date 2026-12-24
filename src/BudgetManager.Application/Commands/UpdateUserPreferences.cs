using BudgetManager.Application.Interfaces;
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
        command.Theme.EnsureOneOf(["system", "light", "dark"]);
        command.DateFormat.EnsureOneOf(["yyyy-MM-dd", "dd.MM.yyyy", "dd/MM/yyyy", "MM/dd/yyyy"]);
        command.DefaultCurrency.EnsureValidCurrency();
        command.FavoriteCurrencies.EnsureValidFavoriteCurrencies();
        command.Language.EnsureOneOf(["en", "pl"]);
        command.Dashboard.EnsureValidDashboard();

        await repository.UpdateCurrentUserPreferencesAsync(command, cancellationToken);
    }
}
