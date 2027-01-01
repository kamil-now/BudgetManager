using System.Data;
using System.Linq.Expressions;
using BudgetManager.Application.Commands;
using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Models;
using BudgetManager.Application.Queries;
using BudgetManager.Application.Services;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

namespace BudgetManager.Infrastructure.Persistence;

public sealed class Repository(
    ApplicationDbContext dbContext,
    ICurrentUserService currentUser,
    IPasswordHasher passwordHasher,
    ISessionTokenGenerator sessionTokenGenerator
    ) : IRepository
{
    public async Task<Guid?> TryGetOwnerIdAsync<T>(Guid id, Expression<Func<T, Guid>> ownerSelector, CancellationToken cancellationToken) where T : Entity
    {
        var ownerIds = await dbContext.Set<T>()
            .AsNoTracking()
            .Where(x => x.Id == id)
            .Select(ownerSelector)
            .ToArrayAsync(cancellationToken);

        return ownerIds.Cast<Guid?>().SingleOrDefault();
    }

    public async Task<Guid?> TryGetSessionUserIdAsync(string tokenHash, CancellationToken cancellationToken)
        => await dbContext.Sessions
            .AsNoTracking()
            .Where(x => x.TokenHash == tokenHash && x.ExpiresAt > DateTimeOffset.UtcNow)
            .Select(x => (Guid?)x.UserId)
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<Guid> CreateAccountAsync(CreateAccountCommand command, CancellationToken cancellationToken)
    {
        var budget = await dbContext.Budgets
            .Include(x => x.Accounts)
            .FirstOrDefaultAsync(x => x.Id == command.BudgetId, cancellationToken)
            ?? throw new NotFoundException($"Budget with ID '{command.BudgetId}' not found.");

        var account = budget.AddAccount(command.Name, command.InitialBalance, command.IsInvestmentAccount);

        await dbContext.SaveChangesAsync(cancellationToken);

        return account.Id;
    }

    public async Task<Guid> CreateAccountTransferAsync(CreateAccountTransferCommand command, CancellationToken cancellationToken)
    {
        var source = await dbContext.GetAsync<Account>(command.AccountId, cancellationToken);
        var target = await dbContext.GetAsync<Account>(command.TargetAccountId, cancellationToken);
        await using var write = await LockBudgetAsync(source.BudgetId, cancellationToken);
        await EnsureBudgetOpenAsync(source.BudgetId, cancellationToken);

        var transfer = AccountTransfer.Transfer(source, target, command.Value, command.Date, command.Title);

        await dbContext.AddAsync(transfer, cancellationToken);

        await SaveWithPositionsCoveredAsync(source.BudgetId, write, cancellationToken);

        return transfer.Id;
    }

    public async Task<Guid> CreateAllocationAsync(CreateAllocationCommand command, CancellationToken cancellationToken)
    {
        await using var write = await LockBudgetAsync(command.BudgetId, cancellationToken);
        await EnsureBudgetOpenAsync(command.BudgetId, cancellationToken);

        var total = new Money(command.Amount, command.Currency);
        var funds = await dbContext.Funds
            .Where(x => x.BudgetId == command.BudgetId)
            .ToListAsync(cancellationToken);

        var allocation = Allocation.Create(command.BudgetId, total, command.Date, command.Title, command.Steps, funds);

        await dbContext.AddAsync(allocation, cancellationToken);

        await SaveWithPositionsCoveredAsync(command.BudgetId, write, cancellationToken);

        return allocation.Id;
    }

    public async Task<Guid> CreateAllocationTemplateAsync(CreateAllocationTemplateCommand command, CancellationToken cancellationToken)
    {
        var budget = await dbContext.GetAsync<Budget>(command.BudgetId, [x => x.AllocationTemplates], cancellationToken);
        var funds = await dbContext.Funds
            .Where(x => x.BudgetId == command.BudgetId)
            .ToListAsync(cancellationToken);

        var template = budget.AddAllocationTemplate(command.Name, command.Steps, funds);

        await dbContext.AddAsync(template, cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);

        return template.Id;
    }

    public async Task<Guid> CreateCurrencyExchangeAsync(CreateCurrencyExchangeCommand command, CancellationToken cancellationToken)
    {
        var source = await dbContext.GetAsync<Account>(command.AccountId, cancellationToken);
        var target = await dbContext.GetAsync<Account>(command.TargetAccountId ?? command.AccountId, cancellationToken);
        await using var write = await LockBudgetAsync(source.BudgetId, cancellationToken);
        await EnsureBudgetOpenAsync(source.BudgetId, cancellationToken);

        var transfer = AccountTransfer.Exchange(source, target, command.Sell, command.Buy, command.Date, command.Title);

        await dbContext.AddAsync(transfer, cancellationToken);

        await SaveWithPositionsCoveredAsync(source.BudgetId, write, cancellationToken);
        return transfer.Id;
    }

    public async Task<Guid> CreateExpenseAsync(CreateExpenseCommand command, CancellationToken cancellationToken)
    {
        var account = await dbContext.GetAsync<Account>(command.AccountId, cancellationToken);
        var fund = await dbContext.GetAsync<Fund>(command.FundId, cancellationToken);
        await using var write = await LockBudgetAsync(account.BudgetId, cancellationToken);
        await EnsureBudgetOpenAsync(account.BudgetId, cancellationToken);

        var transaction = AccountTransaction.Create(account, command.Value, command.Date, command.Title, fund);

        await dbContext.AddAsync(transaction, cancellationToken);

        await SaveWithPositionsCoveredAsync(account.BudgetId, write, cancellationToken);

        return transaction.Id;
    }

    public async Task<Guid> CreateFundAsync(CreateFundCommand command, CancellationToken cancellationToken)
    {
        var budget = await dbContext.GetAsync<Budget>(command.BudgetId, [x => x.Funds], cancellationToken);

        var fund = budget.AddFund(command.Name);

        await dbContext.SaveChangesAsync(cancellationToken);

        return fund.Id;
    }

    public async Task<Guid> CreateIncomeAsync(CreateIncomeCommand command, CancellationToken cancellationToken)
    {
        var account = await dbContext.GetAsync<Account>(command.AccountId, cancellationToken);
        await using var write = await LockBudgetAsync(account.BudgetId, cancellationToken);
        await EnsureBudgetOpenAsync(account.BudgetId, cancellationToken);

        var position = await FindPayingPositionAsync(command.PositionId, cancellationToken);

        var transaction = AccountTransaction.Create(account, command.Value, command.Date, command.Title, position: position);

        await dbContext.AddAsync(transaction, cancellationToken);

        if (command.Allocations.Any())
        {
            var funds = await dbContext.Funds
                .Where(x => x.BudgetId == account.BudgetId)
                .ToListAsync(cancellationToken);

            var allocation = Allocation.CreateForIncome(transaction, command.Allocations, funds);

            await dbContext.AddAsync(allocation, cancellationToken);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        await write.CommitAsync(cancellationToken);

        return transaction.Id;
    }

    public async Task<Guid> CreatePositionAsync(CreatePositionCommand command, CancellationToken cancellationToken)
    {
        var account = await dbContext.GetAsync<Account>(command.AccountId, cancellationToken);
        var fund = await dbContext.GetAsync<Fund>(command.FundId, cancellationToken);
        await using var write = await LockBudgetAsync(account.BudgetId, cancellationToken);
        await EnsureBudgetOpenAsync(account.BudgetId, cancellationToken);

        var position = Position.Create(account, fund, command.Name, command.OpenedOn, command.OpeningValue, command.EarlierPayouts);

        await dbContext.AddAsync(position, cancellationToken);

        await SaveWithPositionsCoveredAsync(account.BudgetId, write, cancellationToken);

        return position.Id;
    }

    public async Task<Guid> CreateBudgetAsync(CreateBudgetCommand command, CancellationToken cancellationToken)
    {
        var budget = Budget.Create(
            currentUser.UserId,
            command.Name,
            command.Accounts.Select(x => (x.Name, x.InitialBalance)),
            command.Funds.Select(x => x.Name));

        return await SaveNewBudgetAsync(budget, command.InitialFundAmounts, cancellationToken);
    }

    public async Task<Guid> CloseBudgetAsync(CloseBudgetCommand command, CancellationToken cancellationToken)
    {
        await using var write = await LockBudgetAsync(command.BudgetId, cancellationToken);
        var budget = await dbContext.Budgets.AsSplitQuery()
            .Include(x => x.Accounts).ThenInclude(x => x.Positions).ThenInclude(x => x.Payouts)
            .Include(x => x.Funds)
            .Include(x => x.AllocationTemplates).ThenInclude(x => x.Steps)
            .SingleOrDefaultAsync(x => x.Id == command.BudgetId, cancellationToken)
            ?? throw new NotFoundException($"Budget {command.BudgetId} not found.");

        var user = await dbContext.GetAsync<User>(currentUser.UserId, cancellationToken);
        var successor = budget.Close(
            command.SuccessorName,
            [.. command.Funds.Select(x => (x.Name, x.ContinuedFundId))],
            await GetAccountBalancesAsync(command.BudgetId, cancellationToken),
            command.ExcludedAccountIds?.ToArray(),
            user.Preferences);

        await SaveNewBudgetAsync(successor, command.InitialFundAmounts, cancellationToken);
        await SaveWithPositionsCoveredAsync(successor.Id, write, cancellationToken);
        return successor.Id;
    }

    public async Task<Guid> CreateUserAsync(CreateUserCommand command, CancellationToken cancellationToken)
    {
        var user = new User
        {
            Name = command.Name,
            Email = command.Email.NormalizeEmail(),
            HashedPassword = passwordHasher.Hash(command.Password),

            Preferences = command.Preferences is null
                ? new UserPreferences()
                : UserPreferences.Create(command.Preferences.Theme, command.Preferences.DateFormat, command.Preferences.DefaultCurrency, command.Preferences.FavoriteCurrencies, command.Preferences.Language)
        };
        await dbContext.AddAsync(user, cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);

        return user.Id;
    }

    public async Task DeleteAccountTransactionAsync(DeleteAccountTransactionCommand command, CancellationToken cancellationToken)
    {
        var transaction = await dbContext.GetAsync<AccountTransaction>(command.Id, [x => x.Account, x => x.Fund, x => x.InTransfer, x => x.OutTransfer, x => x.ClosedPosition], cancellationToken);

        await using var write = await LockBudgetAsync(transaction.Account.BudgetId, cancellationToken);
        await EnsureBudgetOpenAsync(transaction.Account.BudgetId, cancellationToken);
        transaction.EnsureDeletable();

        var allocation = await dbContext.Allocations
            .Include(x => x.Transactions)
            .ThenInclude(x => x.Fund)
            .SingleOrDefaultAsync(x => x.IncomeId == transaction.Id, cancellationToken);
        allocation?.EnsureNotLocked();

        dbContext.Remove(transaction);

        await SaveWithPositionsCoveredAsync(transaction.Account.BudgetId, write, cancellationToken);
    }

    public async Task DeleteAccountTransferAsync(DeleteAccountTransferCommand command, CancellationToken cancellationToken)
    {
        var transfer = await dbContext.GetAsync<AccountTransfer>(command.Id, [x => x.Expense.Account, x => x.Income.Account], cancellationToken);

        await using var write = await LockBudgetAsync(transfer.Expense.Account.BudgetId, cancellationToken);
        await EnsureBudgetOpenAsync(transfer.Expense.Account.BudgetId, cancellationToken);
        transfer.EnsureNotLocked();

        dbContext.Remove(transfer);
        dbContext.Remove(transfer.Income);
        dbContext.Remove(transfer.Expense);

        await SaveWithPositionsCoveredAsync(transfer.Expense.Account.BudgetId, write, cancellationToken);
    }

    public async Task DeleteAllocationAsync(DeleteAllocationCommand command, CancellationToken cancellationToken)
    {
        var allocation = await dbContext.Allocations
            .Include(x => x.Transactions)
            .ThenInclude(x => x.Fund)
            .SingleOrDefaultAsync(x => x.Id == command.Id, cancellationToken)
            ?? throw new NotFoundException($"Allocation {command.Id} not found.");

        await using var write = await LockBudgetAsync(allocation.BudgetId, cancellationToken);
        await EnsureBudgetOpenAsync(allocation.BudgetId, cancellationToken);
        allocation.EnsureNotOfIncome();
        allocation.EnsureNotLocked();

        dbContext.Remove(allocation);

        await SaveWithPositionsCoveredAsync(allocation.BudgetId, write, cancellationToken);
    }

    public async Task DeleteAllocationTemplateAsync(DeleteAllocationTemplateCommand command, CancellationToken cancellationToken)
    {
        var template = await dbContext.GetAsync<AllocationTemplate>(command.Id, cancellationToken);
        await EnsureBudgetOpenAsync(template.BudgetId, cancellationToken);

        dbContext.Remove(template);

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteBudgetAsync(DeleteBudgetCommand command, CancellationToken cancellationToken)
    {
        var budget = await dbContext.GetAsync<Budget>(command.Id, cancellationToken);
        budget.EnsureOpen();

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        // Transfers go first: their Restrict keys block the cascade that deletes the rest of the budget.
        await dbContext.AccountTransfers
            .Where(x => x.Expense.Account.BudgetId == command.Id)
            .ExecuteDeleteAsync(cancellationToken);
        // Not ExecuteDelete: the row version refuses a budget that was closed in the meantime.
        dbContext.Remove(budget);
        var user = await dbContext.GetAsync<User>(currentUser.UserId, cancellationToken);
        user.Preferences.RemoveDashboard(budget.Id);
        await dbContext.SaveChangesAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);
    }

    public async Task DeleteFundAsync(DeleteFundCommand command, CancellationToken cancellationToken)
    {
        var fund = await dbContext.Funds.AsSplitQuery()
            .Include(x => x.AllocationTemplateSteps)
            .Include(x => x.AllocationSteps)
            .Include(x => x.Expenses)
            .Include(x => x.Positions)
            .SingleOrDefaultAsync(x => x.Id == command.Id, cancellationToken)
            ?? throw new NotFoundException($"Fund {command.Id} not found.");

        await EnsureBudgetOpenAsync(fund.BudgetId, cancellationToken);
        fund.EnsureDeletable();
        dbContext.Remove(fund);

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task DeletePositionAsync(DeletePositionCommand command, CancellationToken cancellationToken)
    {
        var budgetId = await GetBudgetIdOfPositionAsync(command.Id, cancellationToken);
        await using var write = await LockBudgetAsync(budgetId, cancellationToken);
        var position = await GetPositionAsync(command.Id, cancellationToken);
        position.EnsureNotLocked();

        dbContext.Remove(position);
        if (position.Result is not null)
        {
            dbContext.Remove(position.Result);
        }

        await SaveWithPositionsCoveredAsync(budgetId, write, cancellationToken);
    }

    public async Task ClosePositionAsync(ClosePositionCommand command, CancellationToken cancellationToken)
    {
        var budgetId = await GetBudgetIdOfPositionAsync(command.Id, cancellationToken);
        await using var write = await LockBudgetAsync(budgetId, cancellationToken);
        var position = await GetPositionAsync(command.Id, cancellationToken);

        var allocation = position.Close(command.ClosedOn, command.Value);

        await SaveBookingAsync(position, null, allocation, write, cancellationToken);
    }

    public async Task ReopenPositionAsync(ReopenPositionCommand command, CancellationToken cancellationToken)
    {
        var budgetId = await GetBudgetIdOfPositionAsync(command.Id, cancellationToken);
        await using var write = await LockBudgetAsync(budgetId, cancellationToken);
        var position = await GetPositionAsync(command.Id, cancellationToken);
        var booked = position.Result;

        position.Reopen();

        await SaveBookingAsync(position, booked, null, write, cancellationToken);
    }

    public async Task DeleteCurrentUserAsync(DeleteUserCommand command, CancellationToken cancellationToken)
    {
        var user = await dbContext.GetAsync<User>(currentUser.UserId, cancellationToken);

        if (!passwordHasher.Verify(command.Password, user.HashedPassword))
        {
            // not an AuthenticationException: that one signs the user out
            throw new ValidationException("Password is incorrect.");
        }

        await DeleteUsersAsync([user.Id], cancellationToken);
    }

    public async Task<SessionDTO?> TryLoginAsync(LoginCommand command, CancellationToken cancellationToken)
    {
        var user = await dbContext.Users.SingleOrDefaultAsync(x => x.Email == command.Email.NormalizeEmail(), cancellationToken);
        if (user is null)
        {
            // hash anyway so an unknown email takes as long as a wrong password
            passwordHasher.Hash(command.Password);

            return null;
        }

        if (!passwordHasher.Verify(command.Password, user.HashedPassword))
        {
            return null;
        }
        var now = DateTimeOffset.UtcNow;

        var openSessions = await dbContext.Sessions
            .Where(x => x.UserId == user.Id && x.ExpiresAt <= now)
            .ToListAsync(cancellationToken);

        dbContext.RemoveRange(openSessions);

        var session = AddSession(user, now + sessionTokenGenerator.Lifetime);

        await dbContext.SaveChangesAsync(cancellationToken);

        return session;
    }

    public async Task LogoutAsync(LogoutCommand command, CancellationToken cancellationToken)
    {
        var hash = sessionTokenGenerator.Hash(command.SessionToken);
        var session = await dbContext.Sessions.SingleOrDefaultAsync(x => x.TokenHash == hash, cancellationToken);
        if (session == null)
        {
            return;
        }

        var demoId = await TryGetDemoIdAsync(session.UserId, cancellationToken);
        if (demoId is not null)
        {
            var demoUserIds = await dbContext.DemoUsers.Where(x => x.DemoId == demoId).Select(x => x.UserId).ToArrayAsync(cancellationToken);
            await DeleteUsersAsync(demoUserIds, cancellationToken);
            return;
        }

        dbContext.Remove(session);

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<SessionDTO> CreateDemoAsync(DemoData demo, CancellationToken cancellationToken)
    {
        foreach (var item in demo.Users)
        {
            dbContext.Add(item.User);
            dbContext.Add(item.Demo);
            dbContext.AddRange(item.Budgets);
            dbContext.AddRange(item.Transfers);
            dbContext.AddRange(item.Allocations);
        }

        var first = demo.Users.First();
        var session = AddSession(first.User, first.Demo.ExpiresAt);

        await dbContext.SaveChangesAsync(cancellationToken);

        return session;
    }

    public async Task<DemoDTO?> TryGetCurrentDemoAsync(CancellationToken cancellationToken)
    {
        var demoId = await TryGetDemoIdAsync(currentUser.UserId, cancellationToken);
        if (demoId is null)
        {
            return null;
        }

        var users = await dbContext.DemoUsers
            .Where(x => x.DemoId == demoId)
            .OrderBy(x => x.Sequence)
            .Select(x => new { x.UserId, x.User.Name, x.Description, x.ExpiresAt })
            .ToArrayAsync(cancellationToken);

        return new DemoDTO(
            users[0].ExpiresAt,
            currentUser.UserId,
            [.. users.Select(x => new DemoDTO.User(x.UserId, x.Name!, x.Description))]);
    }

    public async Task<CurrentUserDTO> SwitchDemoUserAsync(SwitchDemoUserCommand command, CancellationToken cancellationToken)
    {
        var target = await dbContext.Users.SingleAsync(x => x.Id == command.UserId, cancellationToken);

        // Nobody knows the password of a demo user, so its one session is the only way in.
        var session = await dbContext.Sessions.SingleAsync(x => x.UserId == currentUser.UserId, cancellationToken);
        session.UserId = target.Id;

        await dbContext.SaveChangesAsync(cancellationToken);

        return ToCurrentUser(target);
    }

    public async Task<Guid?> TryGetDemoIdAsync(Guid userId, CancellationToken cancellationToken)
        => await dbContext.DemoUsers.Where(x => x.UserId == userId).Select(x => (Guid?)x.DemoId).SingleOrDefaultAsync(cancellationToken);

    public async Task DeleteExpiredDemosAsync(CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var demos = await dbContext.DemoUsers
            .Where(x => x.ExpiresAt <= now)
            .GroupBy(x => x.DemoId)
            .Select(x => x.Select(d => d.UserId).ToArray())
            .ToArrayAsync(cancellationToken);

        foreach (var userIds in demos)
        {
            await DeleteUsersAsync(userIds, cancellationToken);
        }
    }

    public async Task MoveAccountAsync(MoveAccountCommand command, CancellationToken cancellationToken)
    {
        var account = await dbContext.GetAsync<Account>(command.Id, cancellationToken);
        var budget = await dbContext.GetAsync<Budget>(account.BudgetId, [x => x.Accounts], cancellationToken);

        budget.MoveAccount(account, command.Sequence);

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task MoveFundAsync(MoveFundCommand command, CancellationToken cancellationToken)
    {
        var fund = await dbContext.GetAsync<Fund>(command.Id, cancellationToken);
        var budget = await dbContext.GetAsync<Budget>(fund.BudgetId, [x => x.Funds], cancellationToken);

        budget.MoveFund(fund, command.Sequence);

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateAccountAsync(UpdateAccountCommand command, CancellationToken cancellationToken)
    {
        var account = await dbContext.GetAsync<Account>(command.Id, [x => x.Positions], cancellationToken);
        var budget = await dbContext.GetAsync<Budget>(account.BudgetId, [x => x.Accounts], cancellationToken);

        budget.UpdateAccount(account, command.Name, command.IsArchived, command.IsInvestmentAccount);

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateAccountTransferAsync(UpdateAccountTransferCommand command, CancellationToken cancellationToken)
    {
        var transfer = await dbContext.GetAsync<AccountTransfer>(command.Id, [x => x.Expense.Account, x => x.Income.Account], cancellationToken);
        var source = await dbContext.GetAsync<Account>(command.AccountId, cancellationToken);
        var target = await dbContext.GetAsync<Account>(command.TargetAccountId, cancellationToken);
        await using var write = await LockBudgetAsync(transfer.Expense.Account.BudgetId, cancellationToken);
        await EnsureBudgetOpenAsync(transfer.Expense.Account.BudgetId, cancellationToken);

        transfer.UpdateTransfer(source, target, command.Value, command.Date, command.Title);

        await SaveWithPositionsCoveredAsync(transfer.Expense.Account.BudgetId, write, cancellationToken);
    }

    public async Task UpdateAllocationAsync(UpdateAllocationCommand command, CancellationToken cancellationToken)
    {
        var allocation = await dbContext.GetAsync<Allocation>(command.Id, [x => x.Steps, x => x.Transactions], cancellationToken);
        await using var write = await LockBudgetAsync(allocation.BudgetId, cancellationToken);
        await EnsureBudgetOpenAsync(allocation.BudgetId, cancellationToken);

        var funds = await dbContext.Funds
            .Where(x => x.BudgetId == allocation.BudgetId)
            .ToListAsync(cancellationToken);

        allocation.Update(new Money(command.Amount, command.Currency), command.Date, command.Title, command.Steps, funds);

        await SaveWithPositionsCoveredAsync(allocation.BudgetId, write, cancellationToken);
    }

    public async Task UpdateAllocationTemplateAsync(UpdateAllocationTemplateCommand command, CancellationToken cancellationToken)
    {
        var template = await dbContext.GetAsync<AllocationTemplate>(command.Id, [x => x.Steps], cancellationToken);
        var budget = await dbContext.GetAsync<Budget>(template.BudgetId, [x => x.AllocationTemplates], cancellationToken);

        var funds = await dbContext.Funds
            .Where(x => x.BudgetId == template.BudgetId)
            .ToListAsync(cancellationToken);

        budget.UpdateAllocationTemplate(template, command.Name, command.Steps, funds);

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateBudgetAsync(UpdateBudgetCommand command, CancellationToken cancellationToken)
    {
        var budget = await dbContext.GetAsync<Budget>(command.Id, cancellationToken);

        budget.Rename(command.Name);

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdatePositionAsync(UpdatePositionCommand command, CancellationToken cancellationToken)
    {
        var budgetId = await GetBudgetIdOfPositionAsync(command.Id, cancellationToken);
        await using var write = await LockBudgetAsync(budgetId, cancellationToken);
        var position = await GetPositionAsync(command.Id, cancellationToken);
        var account = await dbContext.GetAsync<Account>(command.AccountId, cancellationToken);
        var fund = await dbContext.GetAsync<Fund>(command.FundId, cancellationToken);
        var booked = position.Result;

        var allocation = position.Update(
            account,
            fund,
            command.Name,
            command.OpenedOn,
            command.OpeningValue,
            command.LastValue,
            command.TaxPercent,
            command.ClosedOn,
            command.EarlierPayouts);

        await SaveBookingAsync(position, booked, allocation, write, cancellationToken);
    }

    public async Task UpdateCurrencyExchangeAsync(UpdateCurrencyExchangeCommand command, CancellationToken cancellationToken)
    {
        var transfer = await dbContext.GetAsync<AccountTransfer>(command.Id, [x => x.Expense.Account, x => x.Income.Account], cancellationToken);
        var source = await dbContext.GetAsync<Account>(command.AccountId, cancellationToken);
        var target = await dbContext.GetAsync<Account>(command.TargetAccountId ?? command.AccountId, cancellationToken);
        await using var write = await LockBudgetAsync(transfer.Expense.Account.BudgetId, cancellationToken);
        await EnsureBudgetOpenAsync(transfer.Expense.Account.BudgetId, cancellationToken);

        transfer.UpdateExchange(source, target, command.Sell, command.Buy, command.Date, command.Title);

        await SaveWithPositionsCoveredAsync(transfer.Expense.Account.BudgetId, write, cancellationToken);
    }

    public async Task UpdateExpenseAsync(UpdateExpenseCommand command, CancellationToken cancellationToken)
    {
        var transaction = await dbContext.GetAsync<AccountTransaction>(command.Id, [x => x.Account, x => x.Fund, x => x.InTransfer, x => x.OutTransfer, x => x.ClosedPosition], cancellationToken);

        var account = await dbContext.GetAsync<Account>(command.AccountId, cancellationToken);

        var fund = await dbContext.GetAsync<Fund>(command.FundId, cancellationToken);
        await using var write = await LockBudgetAsync(transaction.Account.BudgetId, cancellationToken);
        await EnsureBudgetOpenAsync(transaction.Account.BudgetId, cancellationToken);

        transaction.Update(account, command.Value, command.Date, command.Title, fund);

        var allocation = await dbContext.Allocations
            .Include(x => x.Transactions)
            .ThenInclude(x => x.Fund)
            .SingleOrDefaultAsync(x => x.IncomeId == transaction.Id, cancellationToken);
        allocation?.FollowIncome(transaction);

        await SaveWithPositionsCoveredAsync(transaction.Account.BudgetId, write, cancellationToken);
    }

    public async Task UpdateFundAsync(UpdateFundCommand command, CancellationToken cancellationToken)
    {
        var fund = await dbContext.GetAsync<Fund>(command.Id, [x => x.Positions], cancellationToken);
        var budget = await dbContext.GetAsync<Budget>(fund.BudgetId, [x => x.Funds], cancellationToken);

        budget.UpdateFund(fund, command.Name, command.IsArchived);

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateIncomeAsync(UpdateIncomeCommand command, CancellationToken cancellationToken)
    {
        var account = await dbContext.GetAsync<Account>(command.AccountId, cancellationToken);

        var transaction = await dbContext.GetAsync<AccountTransaction>(command.Id, [x => x.Account, x => x.Fund, x => x.InTransfer, x => x.OutTransfer, x => x.ClosedPosition], cancellationToken);
        await using var write = await LockBudgetAsync(transaction.Account.BudgetId, cancellationToken);
        await EnsureBudgetOpenAsync(transaction.Account.BudgetId, cancellationToken);

        var position = await FindPayingPositionAsync(command.PositionId, cancellationToken);
        transaction.Update(account, command.Value, command.Date, command.Title, null, position);

        var existingAllocation = await dbContext.Allocations
            .Include(x => x.Transactions)
            .ThenInclude(x => x.Fund)
            .SingleOrDefaultAsync(x => x.IncomeId == transaction.Id, cancellationToken);

        if (command.Allocations is null)
        {
            existingAllocation?.FollowIncome(transaction);
        }
        else
        {
            if (existingAllocation is not null)
            {
                existingAllocation.EnsureNotLocked();
                dbContext.Remove(existingAllocation);
            }
            if (command.Allocations.Any())
            {
                var funds = await dbContext.Funds
                    .Where(x => x.BudgetId == account.BudgetId)
                    .ToListAsync(cancellationToken);

                var allocation = Allocation.CreateForIncome(transaction, command.Allocations, funds);

                await dbContext.AddAsync(allocation, cancellationToken);
            }
        }

        await SaveWithPositionsCoveredAsync(transaction.Account.BudgetId, write, cancellationToken);
    }

    public async Task UpdateInitialBalanceAsync(UpdateInitialBalanceCommand command, CancellationToken cancellationToken)
    {
        var transaction = await dbContext.GetAsync<AccountTransaction>(command.Id, [x => x.Account.Transactions.Where(t => t.IsInitial)], cancellationToken);

        await using var write = await LockBudgetAsync(transaction.Account.BudgetId, cancellationToken);
        await EnsureBudgetOpenAsync(transaction.Account.BudgetId, cancellationToken);

        transaction.UpdateInitialBalance(command.Value, command.Title);

        await SaveWithPositionsCoveredAsync(transaction.Account.BudgetId, write, cancellationToken);
    }

    public async Task UpdateCurrentUserPreferencesAsync(UpdateUserPreferencesCommand command, CancellationToken cancellationToken)
    {
        var user = await dbContext.GetAsync<User>(currentUser.UserId, cancellationToken);

        user.Preferences.Update(command.Theme, command.DateFormat, command.DefaultCurrency, command.FavoriteCurrencies, command.Language);

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateDashboardAsync(UpdateDashboardCommand command, CancellationToken cancellationToken)
    {
        var user = await dbContext.GetAsync<User>(currentUser.UserId, cancellationToken);

        user.Preferences.SetDashboard(command.BudgetId, command.Dashboard);
        command.Dashboard.EnsureShowsOnlyAccounts(await dbContext.Accounts
            .Where(x => x.BudgetId == command.BudgetId)
            .Select(x => x.Id)
            .ToArrayAsync(cancellationToken));

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<AccountDTO> GetAccountAsync(GetAccountQuery query, CancellationToken cancellationToken)
    {
        var account = await dbContext.GetAsync<Account>(query.Id, cancellationToken);

        var balances = BalanceRows.ToBalances(await dbContext.AccountTransactions
            .AsNoTracking()
            .Where(x => x.AccountId == account.Id)
            .GroupBy(x => new { x.AccountId, x.Value.Currency })
            .Select(g => new BalanceRow(g.Key.AccountId, g.Key.Currency, g.Sum(x => x.Value.Amount)))
            .ToArrayAsync(cancellationToken));

        return new AccountDTO
        {
            Id = account.Id,
            Balance = BalanceRows.BalanceOf(balances, account.Id),
            Name = account.Name,
            IsArchived = account.IsArchived,
            IsInvestmentAccount = account.IsInvestmentAccount
        };
    }

    public async Task<AccountTransactionDTO> GetAccountTransactionAsync(GetAccountTransactionQuery query, CancellationToken cancellationToken)
    {
        var transaction = await dbContext.GetAsync<AccountTransaction>(query.Id, cancellationToken);

        var allocation = await dbContext.Allocations
            .Include(x => x.Steps)
            .SingleOrDefaultAsync(x => x.IncomeId == query.Id, cancellationToken);

        return new AccountTransactionDTO(
            transaction.Id,
            transaction.AccountId,
            transaction.Value,
            null,
            transaction.Date,
            null,
            transaction.Title,
            allocation is null ? [] : AllocationStepDTO.Of(allocation.Steps),
            transaction.FundId,
            transaction.PositionId);
    }

    public async Task<AccountTransactionDTO> GetAccountTransferAsync(GetAccountTransferQuery query, CancellationToken cancellationToken)
    {
        var transfer = await dbContext.GetAsync<AccountTransfer>(query.Id, [x => x.Expense, x => x.Income], cancellationToken);

        return new AccountTransactionDTO(
            transfer.Id,
            transfer.Expense.AccountId,
            -transfer.Expense.Value,
            transfer.IsExchange ? transfer.Income.Value : null,
            transfer.Income.Date,
            transfer.Income.AccountId,
            transfer.Income.Title,
            []);
    }

    public async Task<AllocationDTO> GetAllocationAsync(GetAllocationQuery query, CancellationToken cancellationToken)
    {
        var allocation = await dbContext.GetAsync<Allocation>(query.Id, [x => x.Steps, x => x.Transactions], cancellationToken);

        return new AllocationDTO(
            allocation.Id,
            allocation.Currency,
            allocation.Total,
            allocation.Date,
            allocation.Title,
            allocation.IsInitial,
            AllocationStepDTO.Of(allocation.Steps));
    }

    public async Task<IEnumerable<AllocationTemplateDTO>> GetAllocationTemplatesAsync(GetAllocationTemplatesQuery query, CancellationToken cancellationToken)
    {
        var templates = await dbContext.AllocationTemplates
            .Include(x => x.Steps)
            .Where(x => x.BudgetId == query.BudgetId)
            .ToListAsync(cancellationToken);

        var fundNames = await dbContext.Funds
            .Where(x => x.BudgetId == query.BudgetId)
            .Select(x => new { x.Id, x.Name })
            .ToDictionaryAsync(x => x.Id, x => x.Name, cancellationToken);

        return [.. templates
            .OrderBy(x => x.Name)
            .Select(template => new AllocationTemplateDTO(
                template.Id,
                template.Name,
                AllocationPipeline.MinimumOf(template.Steps),
                [.. template.Steps
                    .OrderBy(x => x.Sequence)
                    .Select(x => new AllocationTemplateDTO.Step(x.FundId, fundNames[x.FundId], x.Sequence, x.Type, x.Value))]))];
    }

    public async Task<CurrentUserDTO> GetCurrentUserAsync(CancellationToken cancellationToken)
    {
        var user = await dbContext.GetAsync<User>(currentUser.UserId, cancellationToken);
        return ToCurrentUser(user);
    }

    public async Task<BudgetFeedDTO> GetBudgetFeedAsync(GetBudgetFeedQuery query, CancellationToken cancellationToken)
    {
        var filters = query.Filters;
        var sql = """
        SELECT t."Id",
               CASE WHEN t."Amount" > 0 THEN 0 ELSE 1 END AS "Type",
               t."Date",
               t."CreatedAt",
               t."Title",
               t."AccountId",
               a."Name" AS "AccountName",
               NULL::uuid AS "TargetAccountId",
               NULL::text AS "TargetAccountName",
               t."FundId" AS "FundId",
               cf."Name" AS "FundName",
               t."Amount",
               t."Currency",
               NULL::numeric AS "ReceivedAmount",
               NULL::text AS "ReceivedCurrency",
               t."IsInitial",
               p."Id" AS "PositionId"
        FROM "AccountTransactions" t
        JOIN "Accounts" a ON a."Id" = t."AccountId"
        LEFT JOIN "Funds" cf ON cf."Id" = t."FundId"
        LEFT JOIN "Positions" p ON p."ResultId" = t."Id"
        WHERE a."BudgetId" = @feed_budget_id AND t."Amount" <> 0
          AND NOT EXISTS (SELECT 1 FROM "AccountTransfers" x WHERE x."ExpenseId" = t."Id" OR x."IncomeId" = t."Id")
        UNION ALL
        SELECT tr."Id",
               CASE WHEN e."Currency" = i."Currency" THEN 2 ELSE 3 END,
               i."Date",
               tr."CreatedAt",
               i."Title",
               e."AccountId",
               ea."Name",
               i."AccountId",
               ia."Name",
               NULL, NULL,
               -e."Amount",
               e."Currency",
               CASE WHEN e."Currency" <> i."Currency" THEN i."Amount" END,
               CASE WHEN e."Currency" <> i."Currency" THEN i."Currency" END,
               FALSE,
               NULL::uuid
        FROM "AccountTransfers" tr
        JOIN "AccountTransactions" e ON e."Id" = tr."ExpenseId"
        JOIN "Accounts" ea ON ea."Id" = e."AccountId"
        JOIN "AccountTransactions" i ON i."Id" = tr."IncomeId"
        JOIN "Accounts" ia ON ia."Id" = i."AccountId"
        WHERE ea."BudgetId" = @feed_budget_id
        UNION ALL
        SELECT al."Id",
               4,
               al."Date",
               al."CreatedAt",
               al."Title",
               NULL, NULL, NULL, NULL,
               NULL::uuid,
               s."FundNames",
               s."Amount",
               al."Currency",
               NULL, NULL,
               al."IsInitial",
               NULL::uuid
        FROM "Allocations" al
        JOIN LATERAL (
            SELECT SUM(f."Amount") AS "Amount",
                   string_agg(DISTINCT fu."Name", ', ') AS "FundNames"
            FROM "FundTransactions" f
            JOIN "Funds" fu ON fu."Id" = f."FundId"
            WHERE f."AllocationId" = al."Id") s ON TRUE
        WHERE al."BudgetId" = @feed_budget_id AND al."IncomeId" IS NULL AND s."Amount" IS NOT NULL
        """;
        var rows = dbContext.Database.SqlQueryRaw<FeedRow>(sql, new NpgsqlParameter("feed_budget_id", query.BudgetId));

        if (filters.From is { } from)
        {
            rows = rows.Where(x => x.Date >= from);
        }
        if (filters.To is { } to)
        {
            rows = rows.Where(x => x.Date <= to);
        }
        if (filters.Types is { Length: > 0 } types)
        {
            var codes = types.Select(x => (int)x).Distinct().ToArray();
            rows = rows.Where(x => codes.Contains(x.Type));
        }
        if (filters.AccountId is { } accountId)
        {
            rows = rows.Where(x => x.AccountId == accountId || x.TargetAccountId == accountId);
        }
        if (filters.FundId is { } fundId)
        {
            var linked = dbContext.FundTransactions.Where(f => f.FundId == fundId);

            rows = rows.Where(x => x.FundId == fundId || linked.Any(f => (f.Allocation.IncomeId ?? f.AllocationId) == x.Id));
        }

        if (!string.IsNullOrWhiteSpace(filters.Search))
        {
            var search = filters.Search.Trim().ToLower();
#pragma warning disable CA1862 // EF cannot translate StringComparison to SQL
            rows = rows.Where(x =>
                x.Title!.ToLower().Contains(search)
                || x.AccountName!.ToLower().Contains(search)
                || x.TargetAccountName!.ToLower().Contains(search)
                || x.FundName!.ToLower().Contains(search));
#pragma warning restore CA1862
        }

        var total = await rows.CountAsync(cancellationToken);

        var page = await rows
            .OrderByDescending(x => x.Date)
            .ThenByDescending(x => x.CreatedAt)
            .ThenByDescending(x => x.Id)
            .Skip(filters.Offset)
            .Take(filters.Limit)
            .ToArrayAsync(cancellationToken);

        var itemIds = page
            .Where(x => x.Type is (int)FeedItemType.Income or (int)FeedItemType.Allocation)
            .Select(x => x.Id)
            .ToArray();

        var fundTransactionsByItem = (await dbContext.FundTransactions
                .AsNoTracking()
                .Where(x => itemIds.Contains(x.Allocation.IncomeId ?? x.AllocationId))
                .OrderBy(x => x.CreatedAt)
                .ThenBy(x => x.Id)
                .Select(x => new
                {
                    ItemId = x.Allocation.IncomeId ?? x.AllocationId,
                    FundTransaction = new BudgetFeedDTO.FundTransaction(x.Id, x.FundId, x.Fund.Name, new Money(x.Amount, x.Allocation.Currency))
                })
                .ToArrayAsync(cancellationToken))
            .ToLookup(x => x.ItemId, x => x.FundTransaction);

        var items = page.Select(row =>
        {
            var fundTransactions = fundTransactionsByItem[row.Id];
            return new BudgetFeedDTO.Item(
                row.Id,
                (FeedItemType)row.Type,
                row.Date,
                row.Title,
                row.AccountId,
                row.AccountName,
                row.TargetAccountId,
                row.TargetAccountName,
                row.FundId,
                row.FundName,
                new Money(row.Amount, row.Currency),
                row.ReceivedAmount is { } received && row.ReceivedCurrency is { } currency ? new Money(received, currency) : null,
                row.IsInitial,
                row.PositionId,
                (FeedItemType)row.Type == FeedItemType.Income ? fundTransactions.Sum(x => x.Value.Amount) : 0,
                fundTransactions);
        });

        return new BudgetFeedDTO(items, total, filters.Offset, filters.Limit);
    }

    public async Task<BudgetDTO> GetBudgetAsync(GetBudgetQuery query, CancellationToken cancellationToken)
    {
        var budget = await dbContext.Budgets
            .AsNoTracking()
            .Where(x => x.Id == query.Id)
            .Select(x => new
            {
                x.Id,
                x.Name,
                x.SuccessorId,
                Accounts = x.Accounts
                    .OrderBy(a => a.Sequence)
                    .ThenBy(a => a.Name)
                    .Select(a => new { a.Id, a.Name, a.IsArchived, a.IsInvestmentAccount })
                    .ToList(),
                Funds = x.Funds
                    .OrderBy(f => f.Sequence)
                    .ThenBy(f => f.Name)
                    .Select(f => new { f.Id, f.Name, f.IsArchived, IsUsed = f.AllocationSteps.Any() || f.Expenses.Any() || f.Positions.Any() })
                    .ToList()
            })
            .SingleOrDefaultAsync(cancellationToken) ?? throw new NotFoundException($"Budget {query.Id} not found.");


        var accountBalances = await GetAccountBalancesAsync(query.Id, cancellationToken);

        var fundBalances = await GetFundBalancesAsync(query.Id, cancellationToken);

        var accounts = budget.Accounts
            .Select(a => new AccountDTO
            {
                Id = a.Id,
                Balance = BalanceRows.BalanceOf(accountBalances, a.Id),
                Name = a.Name,
                IsArchived = a.IsArchived,
                IsInvestmentAccount = a.IsInvestmentAccount
            })
            .ToArray();

        var funds = budget.Funds
            .Select(f => new FundDTO
            {
                Id = f.Id,
                Balance = BalanceRows.BalanceOf(fundBalances, f.Id),
                Name = f.Name,
                IsArchived = f.IsArchived,
                IsUsed = f.IsUsed
            })
            .ToArray();

        var positions = await dbContext.Positions
            .AsNoTracking()
            .Include(x => x.Payouts.OrderBy(p => p.Date).ThenBy(p => p.CreatedAt))
            .Where(x => x.Account.BudgetId == query.Id)
            .OrderBy(x => x.OpenedOn)
            .ThenBy(x => x.CreatedAt)
            .ToArrayAsync(cancellationToken);

        var annualNetRois = new List<BudgetDTO.AnnualNetRoi>();
        foreach (var group in positions.GroupBy(x => (x.AccountId, x.OpeningValue.Currency)))
        {
            if (AnnualReturn.PercentOf(group) is { } percent)
            {
                annualNetRois.Add(new BudgetDTO.AnnualNetRoi(group.Key.AccountId, group.Key.Currency, percent));
            }
        }

        return new BudgetDTO
        {
            Id = budget.Id,
            Name = budget.Name,
            SuccessorId = budget.SuccessorId,
            Accounts = accounts,
            Funds = funds,
            Positions = [.. positions.Select(x => new BudgetDTO.Position(
                x.Id,
                x.AccountId,
                x.FundId,
                x.Name,
                x.OpenedOn,
                x.OpeningValue,
                x.LastValue,
                x.LastValueDate,
                x.IsClosed,
                x.TaxPercent,
                AnnualReturn.PercentOf([x]),
                [.. x.Payouts.Select(p => new BudgetDTO.Payout(p.Id, p.AccountId, p.Date, p.Value.Amount))],
                x.EarlierPayouts))],
            AnnualNetRois = annualNetRois,
            Balance = Balance.Sum(accounts.Select(x => x.Balance))
        };
    }

    public async Task<IEnumerable<BudgetListItemDTO>> GetCurrentUserBudgetsAsync(GetBudgetsQuery query, CancellationToken cancellationToken)
    {
        var budgets = await dbContext.Budgets
            .AsNoTracking()
            .Where(x => x.OwnerId == currentUser.UserId)
            .OrderBy(x => x.SuccessorId != null)
            .ThenBy(x => x.Name)
            .Select(x => new { x.Id, x.Name, x.SuccessorId })
            .ToArrayAsync(cancellationToken);

        var totals = (await dbContext.AccountTransactions
                .AsNoTracking()
                .Where(x => x.Account.Budget.OwnerId == currentUser.UserId)
                .GroupBy(x => new { x.Account.BudgetId, x.Value.Currency })
                .Select(g => new { g.Key.BudgetId, g.Key.Currency, Amount = g.Sum(x => x.Value.Amount) })
                .ToArrayAsync(cancellationToken))
            .ToLookup(x => x.BudgetId);

        return [.. budgets.Select(x => new BudgetListItemDTO
        {
            Id = x.Id,
            Name = x.Name,
            SuccessorId = x.SuccessorId,
            Balance = new Balance(totals[x.Id].Select(t => new Money(t.Amount, t.Currency)))
        })];
    }

    public async Task<BudgetStatisticsDTO> GetBudgetStatisticsAsync(GetBudgetStatisticsQuery query, CancellationToken cancellationToken)
    {
        var budgetId = query.BudgetId;
        var filters = query.Filters;

        var structure = await dbContext.Budgets
            .AsNoTracking()
            .Where(x => x.Id == budgetId)
            .Select(x => new
            {
                Accounts = x.Accounts
                    .OrderBy(a => a.Sequence)
                    .ThenBy(a => a.Name)
                    .Select(a => new { a.Id, a.Name, a.IsArchived })
                    .ToList(),
                Funds = x.Funds
                    .OrderBy(f => f.Sequence)
                    .ThenBy(f => f.Name)
                    .Select(f => new { f.Id, f.Name, f.IsArchived })
                    .ToList()
            })
            .SingleOrDefaultAsync(cancellationToken) ?? throw new NotFoundException($"Budget {budgetId} not found.");


        var transactions = dbContext.AccountTransactions.AsNoTracking()
            .Where(x => x.Account.BudgetId == budgetId)
            .Where(x => x.OutTransfer == null && x.InTransfer == null)
            .Where(x => x.Value.Amount != 0)
            .Where(x => (filters.From == null || x.Date >= filters.From) && (filters.To == null || x.Date <= filters.To))
            .Where(x => filters.IncludeInitialBalance || !x.IsInitial);

        var totals = await transactions
            .GroupBy(x => new { IsIncome = x.Value.Amount > 0, x.Value.Currency })
            .Select(g => new Aggregate(
                g.Key.IsIncome,
                g.Key.Currency,
                g.Sum(x => x.Value.Amount),
                g.Average(x => x.Value.Amount),
                g.Min(x => x.Value.Amount),
                g.Max(x => x.Value.Amount)))
            .ToArrayAsync(cancellationToken);

        var accountTotals = await transactions
            .GroupBy(x => new { x.AccountId, IsIncome = x.Value.Amount > 0, x.Value.Currency })
            .Select(g => new AccountAggregate(
                g.Key.AccountId,
                new Aggregate(
                    g.Key.IsIncome,
                    g.Key.Currency,
                    g.Sum(x => x.Value.Amount),
                    g.Average(x => x.Value.Amount),
                    g.Min(x => x.Value.Amount),
                    g.Max(x => x.Value.Amount))))
            .ToArrayAsync(cancellationToken);

        var from = filters.From;
        var to = filters.To;
        var includeInitial = filters.IncludeInitialBalance;

        var fundTotals = await FundMovement.Create(dbContext)
            .AsNoTracking()
            .Where(x => x.BudgetId == budgetId && x.Amount != 0)
            .Where(x => to == null || x.Date <= to)
            .GroupBy(x => new { x.FundId, x.Currency })
            .Select(g => new FundAggregate(
                g.Key.FundId,
                g.Key.Currency,
                g.Sum(x => !x.IsSpending && (from == null || x.Date >= from) && (includeInitial || !x.IsInitial) ? x.Amount : 0),
                g.Sum(x => x.IsSpending && (from == null || x.Date >= from) ? x.Amount : 0),
                g.Sum(x => x.Amount)))
            .ToArrayAsync(cancellationToken);

        var accountTotalsById = accountTotals.ToLookup(x => x.AccountId, x => x.Value);
        var fundTotalsById = fundTotals.ToLookup(x => x.FundId);

        static Dictionary<string, BudgetStatisticsDTO.FundFlow> CreateFlows(IEnumerable<FundAggregate> aggregates)
            => aggregates
                .GroupBy(x => x.Currency)
                .Select(g => (Currency: g.Key, Allocated: g.Sum(x => x.Allocated), Spent: g.Sum(x => x.Spent), Ending: g.Sum(x => x.Ending)))
                .Where(x => x is not { Allocated: 0, Spent: 0, Ending: 0 })
                .ToDictionary(
                    x => x.Currency,
                    x => new BudgetStatisticsDTO.FundFlow(x.Allocated, x.Spent, x.Allocated + x.Spent, x.Ending));

        static Dictionary<string, BudgetStatisticsDTO.Statistics> CreateStatistics(IEnumerable<Aggregate> aggregates, bool isIncome)
            => aggregates
                .Where(x => x.IsIncome == isIncome)
                .ToDictionary(
                    x => x.Currency,
                    x => new BudgetStatisticsDTO.Statistics(x.Total, x.Average, x.Min, x.Max));

        return new BudgetStatisticsDTO
        {
            TotalIncome = CreateStatistics(totals, isIncome: true),
            TotalExpense = CreateStatistics(totals, isIncome: false),
            Accounts = [.. structure.Accounts
                .Where(a => !a.IsArchived || accountTotalsById.Contains(a.Id))
                .Select(account => new BudgetStatisticsDTO.ItemStatistics(
                    Name: account.Name,
                    Income: CreateStatistics(accountTotalsById[account.Id], isIncome: true),
                    Expense: CreateStatistics(accountTotalsById[account.Id], isIncome: false)))],
            FundTotals = CreateFlows(fundTotals),
            Funds = [.. structure.Funds
                .Where(f => !f.IsArchived || fundTotalsById.Contains(f.Id))
                .Select(fund => new BudgetStatisticsDTO.FundStatistics(fund.Id, fund.Name, CreateFlows(fundTotalsById[fund.Id])))]
        };
    }

    public async Task<CurrentUserPreferencesDTO> GetCurrentUserPreferencesAsync(GetUserPreferencesQuery query, CancellationToken cancellationToken)
    {
        var preferences = (await dbContext.GetAsync<User>(currentUser.UserId, cancellationToken)).Preferences;

        return new CurrentUserPreferencesDTO(
            preferences.Theme,
            preferences.DateFormat,
            preferences.DefaultCurrency,
            preferences.FavoriteCurrencies,
            preferences.Language,
            preferences.Dashboards);
    }

    public async Task ImportCurrentUserDataAsync(UserData data, CancellationToken cancellationToken)
    {
        var user = await dbContext.GetAsync<User>(currentUser.UserId, cancellationToken);

        foreach (var (budgetId, dashboard) in user.Preferences.Dashboards)
        {
            data.Preferences.SetDashboard(budgetId, dashboard);
        }
        user.Preferences = data.Preferences;
        await using var write = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        await dbContext.AddRangeAsync(data.Budgets, cancellationToken);
        await dbContext.AddRangeAsync(data.Transfers, cancellationToken);
        await dbContext.AddRangeAsync(data.Allocations, cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);

        foreach (var budget in data.Budgets)
        {
            try
            {
                await EnsurePositionsCoveredAsync(budget.Id, cancellationToken);
            }
            catch (DomainException ex)
            {
                throw new ValidationException($"Budget {budget.Name}: {ex.Message}");
            }
        }

        await write.CommitAsync(cancellationToken);
    }

    public async Task<(string? Name, string Email, UserData Data)> GetCurrentUserDataAsync(CancellationToken cancellationToken)
    {
        // the queries below must see the same data even when the user changes it in another tab
        await using var transaction = await dbContext.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);

        var user = await dbContext.GetAsync<User>(currentUser.UserId, cancellationToken);
        var budgets = await dbContext.Budgets.AsNoTracking().AsSplitQuery()
            .Where(x => x.OwnerId == user.Id)
            .OrderBy(x => x.Name).ThenBy(x => x.CreatedAt)
            .Include(x => x.Accounts.OrderBy(a => a.Sequence).ThenBy(a => a.Name)).ThenInclude(x => x.Transactions.OrderBy(t => t.CreatedAt).ThenBy(t => t.Id))
            .Include(x => x.Accounts).ThenInclude(x => x.Positions).ThenInclude(x => x.Result)
            .Include(x => x.Funds.OrderBy(f => f.Sequence).ThenBy(f => f.Name))
            .Include(x => x.AllocationTemplates.OrderBy(t => t.Name)).ThenInclude(x => x.Steps)
            .ToArrayAsync(cancellationToken);
        var transfers = await dbContext.AccountTransfers.AsNoTracking()
            .Include(x => x.Expense.Account).Include(x => x.Income)
            .Where(x => x.Expense.Account.Budget.OwnerId == user.Id)
            .OrderBy(x => x.CreatedAt).ThenBy(x => x.Id)
            .ToArrayAsync(cancellationToken);
        var allocations = await dbContext.Allocations.AsNoTracking().AsSplitQuery()
            .Include(x => x.Steps).Include(x => x.Transactions.OrderBy(t => t.CreatedAt).ThenBy(t => t.Id))
            .Where(x => x.Budget.OwnerId == user.Id)
            .OrderBy(x => x.CreatedAt).ThenBy(x => x.Id)
            .ToArrayAsync(cancellationToken);

        return (user.Name, user.Email, new UserData(user.Preferences, budgets, transfers, allocations));
    }

    private SessionDTO AddSession(User user, DateTimeOffset expiresAt)
    {
        var token = sessionTokenGenerator.Generate();
        dbContext.Add(new Session
        {
            UserId = user.Id,
            TokenHash = sessionTokenGenerator.Hash(token),
            ExpiresAt = expiresAt,
        });

        return new SessionDTO(token, expiresAt, user.Id, ToCurrentUser(user));
    }

    private async Task<Guid> SaveNewBudgetAsync(Budget budget, IEnumerable<InitialFundAmountDTO>? initialFundAmounts, CancellationToken cancellationToken)
    {
        var allocations = budget.AllocateInitialBalances((initialFundAmounts ?? []).Select(x => (x.FundName, x.Value)));

        await dbContext.AddRangeAsync(allocations, cancellationToken);

        await dbContext.AddAsync(budget, cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);

        return budget.Id;
    }

    private async Task EnsureBudgetOpenAsync(Guid budgetId, CancellationToken cancellationToken)
        => (await dbContext.GetAsync<Budget>(budgetId, cancellationToken)).EnsureOpen();

    private async Task<Position> GetPositionAsync(Guid id, CancellationToken cancellationToken)
    {
        var position = await dbContext.GetAsync<Position>(id, [x => x.Account, x => x.Fund, x => x.Result, x => x.Payouts], cancellationToken);
        await EnsureBudgetOpenAsync(position.Account.BudgetId, cancellationToken);
        return position;
    }

    private async Task<Position?> FindPayingPositionAsync(Guid? id, CancellationToken cancellationToken)
        => id is { } positionId ? await dbContext.GetAsync<Position>(positionId, [x => x.Account], cancellationToken) : null;

    private async Task SaveBookingAsync(Position position, AccountTransaction? booked, Allocation? allocation, IDbContextTransaction write, CancellationToken cancellationToken)
    {
        if (booked is not null && position.Result is null)
        {
            dbContext.Remove(booked);
        }
        else if (booked is not null && await dbContext.Allocations.SingleOrDefaultAsync(x => x.IncomeId == booked.Id, cancellationToken) is { } replaced)
        {
            dbContext.Remove(replaced);
        }
        if (allocation is not null)
        {
            await dbContext.AddAsync(allocation, cancellationToken);
        }

        await SaveWithPositionsCoveredAsync(position.Account.BudgetId, write, cancellationToken);
    }

    // Writes of one budget that hold this lock run one after another, so none of them can miss what another one takes away.
    private async Task<IDbContextTransaction> LockBudgetAsync(Guid budgetId, CancellationToken cancellationToken)
    {
        var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        await dbContext.Database.ExecuteSqlAsync($"""SELECT 1 FROM "Budgets" WHERE "Id" = {budgetId} FOR NO KEY UPDATE""", cancellationToken);
        return transaction;
    }

    private async Task SaveWithPositionsCoveredAsync(Guid budgetId, IDbContextTransaction write, CancellationToken cancellationToken)
    {
        await dbContext.SaveChangesAsync(cancellationToken);
        await EnsurePositionsCoveredAsync(budgetId, cancellationToken);
        await write.CommitAsync(cancellationToken);
    }

    private async Task EnsurePositionsCoveredAsync(Guid budgetId, CancellationToken cancellationToken)
    {
        if (await dbContext.Positions.AnyAsync(x => x.Account.BudgetId == budgetId && !x.IsClosed, cancellationToken))
        {
            var budget = await dbContext.Budgets.AsNoTrackingWithIdentityResolution().AsSplitQuery()
                .Include(x => x.Accounts).ThenInclude(x => x.Positions)
                .Include(x => x.Funds)
                .SingleAsync(x => x.Id == budgetId, cancellationToken);
            budget.EnsurePositionsCovered(
                await GetAccountBalancesAsync(budgetId, cancellationToken),
                await GetFundBalancesAsync(budgetId, cancellationToken));
        }
    }

    private async Task<Guid> GetBudgetIdOfPositionAsync(Guid positionId, CancellationToken cancellationToken)
        => await dbContext.Positions.Where(x => x.Id == positionId).Select(x => x.Account.BudgetId).SingleOrDefaultAsync(cancellationToken);

    private async Task<Dictionary<Guid, Balance>> GetFundBalancesAsync(Guid budgetId, CancellationToken cancellationToken)
        => BalanceRows.ToBalances(await FundMovement.Create(dbContext)
            .AsNoTracking()
            .Where(x => x.BudgetId == budgetId)
            .GroupBy(x => new { x.FundId, x.Currency })
            .Select(g => new BalanceRow(g.Key.FundId, g.Key.Currency, g.Sum(x => x.Amount)))
            .ToArrayAsync(cancellationToken));

    private async Task<Dictionary<Guid, Balance>> GetAccountBalancesAsync(Guid budgetId, CancellationToken cancellationToken)
        => BalanceRows.ToBalances(await dbContext.AccountTransactions
            .AsNoTracking()
            .Where(x => x.Account.BudgetId == budgetId)
            .GroupBy(x => new { x.AccountId, x.Value.Currency })
            .Select(g => new BalanceRow(g.Key.AccountId, g.Key.Currency, g.Sum(x => x.Value.Amount)))
            .ToArrayAsync(cancellationToken));

    private async Task DeleteUsersAsync(Guid[] userIds, CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        // Transfers go first: their Restrict keys block the cascade that deletes the rest of the users' data.
        await dbContext.AccountTransfers
            .Where(x => userIds.Contains(x.Expense.Account.Budget.OwnerId))
            .ExecuteDeleteAsync(cancellationToken);
        await dbContext.Users.Where(x => userIds.Contains(x.Id)).ExecuteDeleteAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);
    }

    private static CurrentUserDTO ToCurrentUser(User user) => new(user.Name ?? user.Email, user.Email);
}

internal sealed record BalanceRow(Guid EntityId, string Currency, decimal Amount);

internal static class BalanceRows
{
    public static Dictionary<Guid, Balance> ToBalances(IEnumerable<BalanceRow> rows)
        => rows
            .GroupBy(x => x.EntityId, x => new Money(x.Amount, x.Currency))
            .ToDictionary(x => x.Key, x => new Balance(x));

    public static Balance BalanceOf(Dictionary<Guid, Balance> balances, Guid entityId)
        => balances.TryGetValue(entityId, out var balance) ? balance : new Balance([]);
}

internal sealed class FundMovement
{
    public Guid FundId { get; init; }
    public Guid BudgetId { get; init; }
    public string Currency { get; init; } = null!;
    public decimal Amount { get; init; }
    public DateTimeOffset Date { get; init; }
    public bool IsInitial { get; init; }
    public bool IsSpending { get; init; }

    public static IQueryable<FundMovement> Create(ApplicationDbContext dbContext)
        => dbContext.FundTransactions
            .Select(x => new FundMovement
            {
                FundId = x.FundId,
                BudgetId = x.Fund.BudgetId,
                Currency = x.Allocation.Currency,
                Amount = x.Amount,
                Date = x.Allocation.Date,
                IsInitial = x.Allocation.IsInitial,
                IsSpending = false
            })
            .Concat(dbContext.AccountTransactions
                .Where(x => x.FundId != null)
                .Select(x => new FundMovement
                {
                    FundId = x.FundId!.Value,
                    BudgetId = x.Fund!.BudgetId,
                    Currency = x.Value.Currency,
                    Amount = x.Value.Amount,
                    Date = x.Date,
                    IsInitial = false,
                    IsSpending = true
                }));
}

internal sealed class FeedRow
{
    public Guid Id { get; set; }
    public int Type { get; set; }
    public DateTimeOffset Date { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public string? Title { get; set; }
    public Guid? AccountId { get; set; }
    public string? AccountName { get; set; }
    public Guid? TargetAccountId { get; set; }
    public string? TargetAccountName { get; set; }
    public Guid? FundId { get; set; }
    public string? FundName { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = null!;
    public decimal? ReceivedAmount { get; set; }
    public string? ReceivedCurrency { get; set; }
    public bool IsInitial { get; set; }
    public Guid? PositionId { get; set; }
}

internal sealed record Aggregate(bool IsIncome, string Currency, decimal Total, decimal Average, decimal Min, decimal Max);

internal sealed record AccountAggregate(Guid AccountId, Aggregate Value);

internal sealed record FundAggregate(Guid FundId, string Currency, decimal Allocated, decimal Spent, decimal Ending);
