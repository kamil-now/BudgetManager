using System.Linq.Expressions;
using BudgetManager.Application.Commands;
using BudgetManager.Application.Models;
using BudgetManager.Application.Queries;
using BudgetManager.Domain.Entities;

namespace BudgetManager.Application.Interfaces;

public interface IRepository
{
    Task<Guid?> TryGetOwnerIdAsync<T>(Guid id, Expression<Func<T, Guid>> ownerSelector, CancellationToken cancellationToken) where T : Entity;

    Task<Guid?> TryGetSessionUserIdAsync(string tokenHash, CancellationToken cancellationToken);

    Task<Guid> CreateAccountAsync(CreateAccountCommand command, CancellationToken cancellationToken);
    Task<Guid> CreateAccountTransferAsync(CreateAccountTransferCommand command, CancellationToken cancellationToken);
    Task<Guid> CreateAllocationAsync(CreateAllocationCommand command, CancellationToken cancellationToken);
    Task<Guid> CreateAllocationTemplateAsync(CreateAllocationTemplateCommand command, CancellationToken cancellationToken);
    Task<Guid> CreateFundAsync(CreateFundCommand command, CancellationToken cancellationToken);
    Task<Guid> CreateCurrencyExchangeAsync(CreateCurrencyExchangeCommand command, CancellationToken cancellationToken);
    Task<Guid> CreateExpenseAsync(CreateExpenseCommand command, CancellationToken cancellationToken);
    Task<Guid> CreateIncomeAsync(CreateIncomeCommand command, CancellationToken cancellationToken);
    Task<Guid> CreatePositionAsync(CreatePositionCommand command, CancellationToken cancellationToken);
    Task<Guid> CreateBudgetAsync(CreateBudgetCommand command, CancellationToken cancellationToken);
    Task<Guid> CloseBudgetAsync(CloseBudgetCommand command, CancellationToken cancellationToken);
    Task<Guid> CreateUserAsync(CreateUserCommand command, CancellationToken cancellationToken);

    Task DeleteAccountTransactionAsync(DeleteAccountTransactionCommand command, CancellationToken cancellationToken);
    Task DeleteAccountTransferAsync(DeleteAccountTransferCommand command, CancellationToken cancellationToken);
    Task DeleteAllocationAsync(DeleteAllocationCommand command, CancellationToken cancellationToken);
    Task DeleteAllocationTemplateAsync(DeleteAllocationTemplateCommand command, CancellationToken cancellationToken);
    Task DeleteBudgetAsync(DeleteBudgetCommand command, CancellationToken cancellationToken);
    Task DeleteFundAsync(DeleteFundCommand command, CancellationToken cancellationToken);
    Task DeletePositionAsync(DeletePositionCommand command, CancellationToken cancellationToken);
    Task DeleteCurrentUserAsync(DeleteUserCommand command, CancellationToken cancellationToken);

    Task ImportCurrentUserDataAsync(UserData data, CancellationToken cancellationToken);

    Task<SessionDTO?> TryLoginAsync(LoginCommand command, CancellationToken cancellationToken);
    Task<SessionDTO> CreateDemoAsync(DemoData demo, CancellationToken cancellationToken);
    Task<DemoDTO?> TryGetCurrentDemoAsync(CancellationToken cancellationToken);
    Task<CurrentUserDTO> SwitchDemoUserAsync(SwitchDemoUserCommand command, CancellationToken cancellationToken);
    Task<Guid?> TryGetDemoIdAsync(Guid userId, CancellationToken cancellationToken);
    Task DeleteExpiredDemosAsync(CancellationToken cancellationToken);
    Task LogoutAsync(LogoutCommand command, CancellationToken cancellationToken);

    Task MoveAccountAsync(MoveAccountCommand command, CancellationToken cancellationToken);
    Task MoveFundAsync(MoveFundCommand command, CancellationToken cancellationToken);

    Task ClosePositionAsync(ClosePositionCommand command, CancellationToken cancellationToken);
    Task ReopenPositionAsync(ReopenPositionCommand command, CancellationToken cancellationToken);

    Task UpdateAccountAsync(UpdateAccountCommand command, CancellationToken cancellationToken);
    Task UpdateAccountTransferAsync(UpdateAccountTransferCommand command, CancellationToken cancellationToken);
    Task UpdateAllocationAsync(UpdateAllocationCommand command, CancellationToken cancellationToken);
    Task UpdateAllocationTemplateAsync(UpdateAllocationTemplateCommand command, CancellationToken cancellationToken);
    Task UpdateBudgetAsync(UpdateBudgetCommand command, CancellationToken cancellationToken);
    Task UpdateFundAsync(UpdateFundCommand command, CancellationToken cancellationToken);
    Task UpdateCurrencyExchangeAsync(UpdateCurrencyExchangeCommand command, CancellationToken cancellationToken);
    Task UpdateExpenseAsync(UpdateExpenseCommand command, CancellationToken cancellationToken);
    Task UpdateIncomeAsync(UpdateIncomeCommand command, CancellationToken cancellationToken);
    Task UpdateInitialBalanceAsync(UpdateInitialBalanceCommand command, CancellationToken cancellationToken);
    Task UpdatePositionAsync(UpdatePositionCommand command, CancellationToken cancellationToken);
    Task UpdateCurrentUserPreferencesAsync(UpdateUserPreferencesCommand command, CancellationToken cancellationToken);
    Task UpdateDashboardAsync(UpdateDashboardCommand command, CancellationToken cancellationToken);

    Task<AccountDTO> GetAccountAsync(GetAccountQuery query, CancellationToken cancellationToken);
    Task<AccountTransactionDTO> GetAccountTransactionAsync(GetAccountTransactionQuery query, CancellationToken cancellationToken);
    Task<AccountTransactionDTO> GetAccountTransferAsync(GetAccountTransferQuery query, CancellationToken cancellationToken);
    Task<AllocationDTO> GetAllocationAsync(GetAllocationQuery query, CancellationToken cancellationToken);
    Task<IEnumerable<AllocationTemplateDTO>> GetAllocationTemplatesAsync(GetAllocationTemplatesQuery query, CancellationToken cancellationToken);
    Task<CurrentUserDTO> GetCurrentUserAsync(CancellationToken cancellationToken);
    Task<BudgetFeedDTO> GetBudgetFeedAsync(GetBudgetFeedQuery query, CancellationToken cancellationToken);
    Task<BudgetDTO> GetBudgetAsync(GetBudgetQuery query, CancellationToken cancellationToken);
    Task<IEnumerable<BudgetListItemDTO>> GetCurrentUserBudgetsAsync(GetBudgetsQuery query, CancellationToken cancellationToken);
    Task<BudgetStatisticsDTO> GetBudgetStatisticsAsync(GetBudgetStatisticsQuery query, CancellationToken cancellationToken);
    Task<CurrentUserPreferencesDTO> GetCurrentUserPreferencesAsync(GetUserPreferencesQuery query, CancellationToken cancellationToken);
    Task<(string? Name, string Email, UserData Data)> GetCurrentUserDataAsync(CancellationToken cancellationToken);
}
