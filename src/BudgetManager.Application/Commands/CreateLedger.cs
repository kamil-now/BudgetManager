using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Models;
using BudgetManager.Application.Security;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;

namespace BudgetManager.Application.Commands;

public record CreateLedgerCommand(
  string Name,
  IEnumerable<CreateBudgetDTO> Budgets,
  IEnumerable<CreateAccountDTO> Accounts,
  IEnumerable<InitialFundAmountDTO>? InitialFundAmounts = null
) : IRequest<Guid>, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources => [];
}

public sealed class CreateLedgerHandler(IRepository repository) : IRequestHandler<CreateLedgerCommand, Guid>
{
    public async Task<Guid> Handle(CreateLedgerCommand command, CancellationToken cancellationToken)
    {
        command.Name.EnsureNotEmpty("Ledger name").EnsureNotLongerThan(Constants.MaxNameLength, "Ledger name");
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

        command.Budgets.EnsureNotEmpty();

        if (command.Budgets.Any(x => x == null))
        {
            throw new ValidationException("Budget cannot be empty.");
        }

        foreach (var budget in command.Budgets)
        {
            budget.Name.EnsureNotEmpty("Budget name").EnsureNotLongerThan(Constants.MaxNameLength, "Budget name");
            budget.Funds.EnsureNotEmpty().EnsureValidFunds();
        }

        command.InitialFundAmounts.EnsureValidInitialFundAmounts();

        return await repository.CreateLedgerAsync(command, cancellationToken);
    }
}
