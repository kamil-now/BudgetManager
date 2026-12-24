using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Models;
using BudgetManager.Application.Security;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;

namespace BudgetManager.Application.Commands;

public record CreateUserCommand(
  string Email,
  string Password,
  string? Name,
  UserPreferencesDTO? Preferences = null
) : IRequest<Guid>, IAnonymousRequest;

public sealed class CreateUserHandler(IRepository repository, IRegistrationAllowlist allowlist) : IRequestHandler<CreateUserCommand, Guid>
{
    public async Task<Guid> Handle(CreateUserCommand command, CancellationToken cancellationToken)
    {
        var email = command.Email.NormalizeEmail();

        command.Email.NormalizeEmail().EnsureValidEmail(nameof(command.Email));
        command.Name?.EnsureNotEmpty().EnsureNotLongerThan(Constants.MaxNameLength);
        command.Password.EnsureValidPassword();
        if (command.Preferences is not null)
        {
            command.Preferences.Theme.EnsureOneOf(["system", "light", "dark"]);
            command.Preferences.DateFormat.EnsureOneOf(["yyyy-MM-dd", "dd.MM.yyyy", "dd/MM/yyyy", "MM/dd/yyyy"]);
            command.Preferences.DefaultCurrency.EnsureValidCurrency();
            command.Preferences.FavoriteCurrencies.EnsureValidFavoriteCurrencies();
            command.Preferences.Language.EnsureOneOf(["en", "pl"]);
            command.Preferences.Dashboard.EnsureValidDashboard();
        }
        if (!await allowlist.IsAllowedAsync(email, cancellationToken))
        {
            throw new ValidationException("This email is not allowed to register.");
        }

        return await repository.CreateUserAsync(command, cancellationToken);
    }
}
