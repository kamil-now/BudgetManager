using BudgetManager.Application.Commands;
using BudgetManager.Application.Models;
using BudgetManager.Application.Queries;

namespace BudgetManager.Application.Interfaces;

public interface IRepository
{
    Task<Guid> CreateAccountAsync(CreateAccountCommand command, CancellationToken cancellationToken);
    Task<Guid> CreateAccountTransferAsync(CreateAccountTransferCommand command, CancellationToken cancellationToken);
    Task<Guid> CreateAllocationAsync(CreateAllocationCommand command, CancellationToken cancellationToken);
    Task<Guid> CreateAllocationTemplateAsync(CreateAllocationTemplateCommand command, CancellationToken cancellationToken);
    Task<Guid> CreateBudgetAsync(CreateBudgetCommand command, CancellationToken cancellationToken);
    Task<Guid> CreateCurrencyExchangeAsync(CreateCurrencyExchangeCommand command, CancellationToken cancellationToken);
    Task<Guid> CreateExpenseAsync(CreateExpenseCommand command, CancellationToken cancellationToken);
    Task<Guid> CreateIncomeAsync(CreateIncomeCommand command, CancellationToken cancellationToken);
    Task<Guid> CreateLedgerAsync(CreateLedgerCommand command, CancellationToken cancellationToken);
    Task<Guid> CreateUserAsync(CreateUserCommand command, CancellationToken cancellationToken);

    Task DeleteAccountTransactionAsync(DeleteAccountTransactionCommand command, CancellationToken cancellationToken);
    Task DeleteAccountTransferAsync(DeleteAccountTransferCommand command, CancellationToken cancellationToken);
    Task DeleteAllocationAsync(DeleteAllocationCommand command, CancellationToken cancellationToken);
    Task DeleteAllocationTemplateAsync(DeleteAllocationTemplateCommand command, CancellationToken cancellationToken);
    Task DeleteBudgetAsync(DeleteBudgetCommand command, CancellationToken cancellationToken);
    Task DeleteCurrentUserAsync(DeleteUserCommand command, CancellationToken cancellationToken);

    Task<SessionDTO?> TryLoginAsync(LoginCommand command, CancellationToken cancellationToken);
    Task LogoutAsync(LogoutCommand command, CancellationToken cancellationToken);

    Task MoveAccountAsync(MoveAccountCommand command, CancellationToken cancellationToken);
    Task MoveBudgetAsync(MoveBudgetCommand command, CancellationToken cancellationToken);
    Task MoveFundAsync(MoveFundCommand command, CancellationToken cancellationToken);

    Task UpdateAccountAsync(UpdateAccountCommand command, CancellationToken cancellationToken);
    Task UpdateAccountTransferAsync(UpdateAccountTransferCommand command, CancellationToken cancellationToken);
    Task UpdateAllocationAsync(UpdateAllocationCommand command, CancellationToken cancellationToken);
    Task UpdateAllocationTemplateAsync(UpdateAllocationTemplateCommand command, CancellationToken cancellationToken);
    Task UpdateBudgetAsync(UpdateBudgetCommand command, CancellationToken cancellationToken);
    Task UpdateCurrencyExchangeAsync(UpdateCurrencyExchangeCommand command, CancellationToken cancellationToken);
    Task UpdateExpenseAsync(UpdateExpenseCommand command, CancellationToken cancellationToken);
    Task UpdateIncomeAsync(UpdateIncomeCommand command, CancellationToken cancellationToken);
    Task UpdateUserPreferencesAsync(UpdateUserPreferencesCommand command, CancellationToken cancellationToken);

    Task<AccountDTO> GetAccountAsync(GetAccountQuery query, CancellationToken cancellationToken);

    Task<CurrentUserDTO> GetCurrentUserAsync(CancellationToken cancellationToken);
}
