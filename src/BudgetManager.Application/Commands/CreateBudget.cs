using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Models;
using BudgetManager.Application.Security;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;

namespace BudgetManager.Application.Commands;

public record CreateBudgetCommand(
  string Name,
  IEnumerable<CreateFundDTO> Funds,
  IEnumerable<CreateAccountDTO> Accounts,
  IEnumerable<InitialFundAmountDTO>? InitialFundAmounts = null
) : IRequest<Guid>, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources => [];
}

public sealed class CreateBudgetHandler(IRepository repository) : IRequestHandler<CreateBudgetCommand, Guid>
{
    public async Task<Guid> Handle(CreateBudgetCommand command, CancellationToken cancellationToken)
    {
        command.Name.EnsureNotEmpty("Budget name").EnsureNotLongerThan(Constants.MaxNameLength, "Budget name");
        command.Accounts.EnsureNotEmpty();

        if (command.Accounts.Any(x => x == null))
        {
            throw new ValidationException("Account cannot be empty.");
        }

        foreach (var account in command.Accounts)
        {
            account.Name.EnsureNotEmpty("Account name").EnsureNotLongerThan(Constants.MaxNameLength, "Account name");
            account.InitialBalance.EnsureValidMoney($"InitialBalance of {account.Name}");
        }

        command.Funds.EnsureNotEmpty().EnsureValidFunds();

        command.InitialFundAmounts.EnsureValidInitialFundAmounts();

        return await repository.CreateBudgetAsync(command, cancellationToken);
    }
}
