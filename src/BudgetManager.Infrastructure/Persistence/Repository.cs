using System.Data;
using System.Linq.Expressions;
using BudgetManager.Application.Commands;
using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Models;
using BudgetManager.Application.Queries;
using BudgetManager.Application.Services;
using BudgetManager.Application.Validators;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Models;
using Microsoft.EntityFrameworkCore;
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
        var ledger = await dbContext.Ledgers
            .Include(x => x.Accounts)
            .FirstOrDefaultAsync(x => x.Id == command.LedgerId, cancellationToken)
            ?? throw new NotFoundException($"Ledger with ID '{command.LedgerId}' not found.");

        var account = ledger.AddAccount(command.Name, command.InitialBalance);

        await dbContext.SaveChangesAsync(cancellationToken);

        return account.Id;
    }

    public async Task<Guid> CreateAccountTransferAsync(CreateAccountTransferCommand command, CancellationToken cancellationToken)
    {
        var source = await dbContext.GetAsync<Account>(command.AccountId, cancellationToken);
        var target = await dbContext.GetAsync<Account>(command.TargetAccountId, cancellationToken);

        var transfer = AccountTransfer.Transfer(source, target, command.Value, command.Date, command.Title);

        await dbContext.AddAsync(transfer, cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);

        return transfer.Id;
    }

    public async Task<Guid> CreateAllocationAsync(CreateAllocationCommand command, CancellationToken cancellationToken)
    {
        var total = new Money(command.Amount, command.Currency);
        var funds = await dbContext.Funds
            .Where(x => x.Budget.LedgerId == command.LedgerId)
            .Include(x => x.Budget)
            .ToListAsync(cancellationToken);

        var allocation = Allocation.Create(command.LedgerId, total, command.Date, command.Title, command.Steps, funds);

        await dbContext.AddAsync(allocation, cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);

        return allocation.Id;
    }

    public async Task<Guid> CreateAllocationTemplateAsync(CreateAllocationTemplateCommand command, CancellationToken cancellationToken)
    {
        var ledger = await dbContext.GetAsync<Ledger>(command.LedgerId, [x => x.AllocationTemplates], cancellationToken);
        var funds = await dbContext.Funds
            .Where(x => x.Budget.LedgerId == command.LedgerId)
            .Include(x => x.Budget)
            .ToListAsync(cancellationToken);

        var template = ledger.AddAllocationTemplate(command.Name, command.Steps, funds);

        await dbContext.AddAsync(template, cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);

        return template.Id;
    }

    public async Task<Guid> CreateBudgetAsync(CreateBudgetCommand command, CancellationToken cancellationToken)
    {
        var ledger = await dbContext.GetAsync<Ledger>(command.LedgerId, [x => x.Budgets], cancellationToken);

        var budget = ledger.AddBudget(command.Name, command.Funds.Select(x => x.Name));

        await dbContext.AddAsync(budget, cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);

        return budget.Id;
    }

    public async Task<Guid> CreateCurrencyExchangeAsync(CreateCurrencyExchangeCommand command, CancellationToken cancellationToken)
    {
        var source = await dbContext.GetAsync<Account>(command.AccountId, cancellationToken);
        var target = await dbContext.GetAsync<Account>(command.TargetAccountId ?? command.AccountId, cancellationToken);

        var transfer = AccountTransfer.Exchange(source, target, command.Sell, command.Buy, command.Date, command.Title);

        await dbContext.AddAsync(transfer, cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);
        return transfer.Id;
    }

    public async Task<Guid> CreateExpenseAsync(CreateExpenseCommand command, CancellationToken cancellationToken)
    {
        var account = await dbContext.GetAsync<Account>(command.AccountId, cancellationToken);
        var fund = await dbContext.GetAsync<Fund>(command.FundId, [x => x.Budget], cancellationToken);

        var transaction = AccountTransaction.Create(account, command.Value, command.Date, command.Title, fund);

        await dbContext.AddAsync(transaction, cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);

        return transaction.Id;
    }

    public async Task<Guid> CreateIncomeAsync(CreateIncomeCommand command, CancellationToken cancellationToken)
    {
        var account = await dbContext.GetAsync<Account>(command.AccountId, cancellationToken);

        var transaction = AccountTransaction.Create(account, command.Value, command.Date, command.Title);

        await dbContext.AddAsync(transaction, cancellationToken);

        if (command.Allocations.Any())
        {
            var funds = await dbContext.Funds
                .Where(x => x.Budget.LedgerId == account.LedgerId)
                .Include(x => x.Budget)
                .ToListAsync(cancellationToken);

            var allocation = Allocation.CreateForIncome(transaction, command.Allocations, funds);

            await dbContext.AddAsync(allocation, cancellationToken);
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        return transaction.Id;
    }

    public async Task<Guid> CreateLedgerAsync(CreateLedgerCommand command, CancellationToken cancellationToken)
    {
        var ledger = Ledger.Create(
            currentUser.UserId,
            command.Name,
            command.Accounts.Select(x => (x.Name, x.InitialBalance)),
            command.Budgets.Select(x => (x.Name, x.Funds.Select(f => f.Name))));

        var allocations = ledger.AllocateInitialBalances(
            (command.InitialFundAmounts ?? []).Select(x => (x.BudgetName, x.FundName, x.Value)));

        await dbContext.AddRangeAsync(allocations, cancellationToken);

        await dbContext.AddAsync(ledger, cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);

        return ledger.Id;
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
                : UserPreferences.Create(command.Preferences.Theme, command.Preferences.DateFormat, command.Preferences.DefaultCurrency, command.Preferences.FavoriteCurrencies, command.Preferences.Language, command.Preferences.Dashboard)
        };
        await dbContext.AddAsync(user, cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);

        return user.Id;
    }

    public async Task DeleteAccountTransactionAsync(DeleteAccountTransactionCommand command, CancellationToken cancellationToken)
    {
        var transaction = await dbContext.GetAsync<AccountTransaction>(command.Id, [x => x.Account, x => x.Fund, x => x.InTransfer, x => x.OutTransfer], cancellationToken);

        transaction.EnsureDeletable();

        var allocation = await dbContext.Allocations
            .Include(x => x.Transactions)
            .ThenInclude(x => x.Fund)
            .SingleOrDefaultAsync(x => x.IncomeId == transaction.Id, cancellationToken);
        allocation?.EnsureNotLocked();

        dbContext.Remove(transaction);

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteAccountTransferAsync(DeleteAccountTransferCommand command, CancellationToken cancellationToken)
    {
        var transfer = await dbContext.GetAsync<AccountTransfer>(command.Id, [x => x.Expense.Account, x => x.Income.Account], cancellationToken);

        transfer.EnsureNotLocked();

        dbContext.Remove(transfer);
        dbContext.Remove(transfer.Income);
        dbContext.Remove(transfer.Expense);

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteAllocationAsync(DeleteAllocationCommand command, CancellationToken cancellationToken)
    {
        var allocation = await dbContext.Allocations
            .Include(x => x.Transactions)
            .ThenInclude(x => x.Fund)
            .SingleOrDefaultAsync(x => x.Id == command.Id, cancellationToken)
            ?? throw new NotFoundException($"Allocation {command.Id} not found.");

        allocation.EnsureNotOfIncome();
        allocation.EnsureNotLocked();

        dbContext.Remove(allocation);

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteAllocationTemplateAsync(DeleteAllocationTemplateCommand command, CancellationToken cancellationToken)
    {
        var template = await dbContext.GetAsync<AllocationTemplate>(command.Id, cancellationToken);

        dbContext.Remove(template);

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteBudgetAsync(DeleteBudgetCommand command, CancellationToken cancellationToken)
    {
        var budget = await dbContext.GetAsync<Budget>(command.Id, cancellationToken);

        var funds = await dbContext.Funds
            .Where(x => x.Budget.Id == command.Id)
            .Include(x => x.AllocationTemplateSteps)
            .Include(x => x.AllocationSteps)
            .Include(x => x.Expenses)
            .ToListAsync(cancellationToken);

        foreach (var fund in funds)
        {
            fund.EnsureDeletable();
            dbContext.Remove(fund);
        }

        dbContext.Remove(budget);

        await dbContext.SaveChangesAsync(cancellationToken);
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
            dbContext.AddRange(item.Ledgers);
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
        var ledger = await dbContext.GetAsync<Ledger>(account.LedgerId, [x => x.Accounts], cancellationToken);

        ledger.MoveAccount(account, command.Sequence);

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task MoveBudgetAsync(MoveBudgetCommand command, CancellationToken cancellationToken)
    {
        var budget = await dbContext.GetAsync<Budget>(command.Id, cancellationToken);
        var ledger = await dbContext.GetAsync<Ledger>(budget.LedgerId, [x => x.Budgets], cancellationToken);

        ledger.MoveBudget(budget, command.Sequence);

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task MoveFundAsync(MoveFundCommand command, CancellationToken cancellationToken)
    {
        var fund = await dbContext.GetAsync<Fund>(command.Id, [x => x.Budget.Funds], cancellationToken);
        var source = fund.Budget;
        var target = source.Id == command.BudgetId ? source : await dbContext.GetAsync<Budget>(command.BudgetId, [x => x.Funds], cancellationToken);

        source.MoveFund(fund, target, command.Sequence);

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateAccountAsync(UpdateAccountCommand command, CancellationToken cancellationToken)
    {
        var account = await dbContext.GetAsync<Account>(command.Id, cancellationToken);
        var ledger = await dbContext.GetAsync<Ledger>(account.LedgerId, [x => x.Accounts], cancellationToken);

        ledger.UpdateAccount(account, command.Name, command.IsArchived);

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateAccountTransferAsync(UpdateAccountTransferCommand command, CancellationToken cancellationToken)
    {
        var transfer = await dbContext.GetAsync<AccountTransfer>(command.Id, [x => x.Expense.Account, x => x.Income.Account], cancellationToken);
        var source = await dbContext.GetAsync<Account>(command.AccountId, cancellationToken);
        var target = await dbContext.GetAsync<Account>(command.TargetAccountId, cancellationToken);

        transfer.UpdateTransfer(source, target, command.Value, command.Date, command.Title);

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateAllocationAsync(UpdateAllocationCommand command, CancellationToken cancellationToken)
    {
        var allocation = await dbContext.GetAsync<Allocation>(command.Id, [x => x.Steps, x => x.Transactions], cancellationToken);

        var funds = await dbContext.Funds
            .Where(x => x.Budget.LedgerId == allocation.LedgerId)
            .Include(x => x.Budget)
            .ToListAsync(cancellationToken);

        allocation.Update(new Money(command.Amount, command.Currency), command.Date, command.Title, command.Steps, funds);

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateAllocationTemplateAsync(UpdateAllocationTemplateCommand command, CancellationToken cancellationToken)
    {
        var template = await dbContext.GetAsync<AllocationTemplate>(command.Id, [x => x.Steps], cancellationToken);
        var ledger = await dbContext.GetAsync<Ledger>(template.LedgerId, [x => x.AllocationTemplates], cancellationToken);

        var funds = await dbContext.Funds
            .Where(x => x.Budget.LedgerId == template.LedgerId)
            .Include(x => x.Budget)
            .ToListAsync(cancellationToken);

        ledger.UpdateAllocationTemplate(template, command.Name, command.Steps, funds);

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateBudgetAsync(UpdateBudgetCommand command, CancellationToken cancellationToken)
    {
        var budget = await dbContext.GetAsync<Budget>(command.Id, [x => x.Funds], cancellationToken);

        var ledger = await dbContext.GetAsync<Ledger>(budget.LedgerId, [x => x.Budgets], cancellationToken);

        var existingIds = budget.Funds.Select(x => x.Id).ToHashSet();

        ledger.RenameBudget(budget, command.Name);
        var removed = budget.ReplaceFunds([.. command.Funds.Select(x => (x.Id, x.Name, x.IsArchived))]);

        foreach (var fund in budget.Funds.Where(x => !existingIds.Contains(x.Id)))
        {
            await dbContext.AddAsync(fund, cancellationToken);
        }

        var removedIds = removed.Select(x => x.Id).ToArray();

        var removedFunds = await dbContext.Funds
            .Where(x => removedIds.Contains(x.Id))
            .Include(x => x.AllocationTemplateSteps)
            .Include(x => x.AllocationSteps)
            .Include(x => x.Expenses)
            .ToListAsync(cancellationToken);

        foreach (var fund in removedFunds)
        {
            fund.EnsureDeletable();
            dbContext.Remove(fund);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateCurrencyExchangeAsync(UpdateCurrencyExchangeCommand command, CancellationToken cancellationToken)
    {
        var transfer = await dbContext.GetAsync<AccountTransfer>(command.Id, [x => x.Expense.Account, x => x.Income.Account], cancellationToken);
        var source = await dbContext.GetAsync<Account>(command.AccountId, cancellationToken);
        var target = await dbContext.GetAsync<Account>(command.TargetAccountId ?? command.AccountId, cancellationToken);

        transfer.UpdateExchange(source, target, command.Sell, command.Buy, command.Date, command.Title);

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateExpenseAsync(UpdateExpenseCommand command, CancellationToken cancellationToken)
    {
        var transaction = await dbContext.GetAsync<AccountTransaction>(command.Id, [x => x.Account, x => x.Fund, x => x.InTransfer, x => x.OutTransfer], cancellationToken);

        var account = await dbContext.GetAsync<Account>(command.AccountId, cancellationToken);

        var fund = await dbContext.GetAsync<Fund>(command.FundId, [x => x.Budget], cancellationToken);

        transaction.Update(account, command.Value, command.Date, command.Title, fund);

        var allocation = await dbContext.Allocations
            .Include(x => x.Transactions)
            .ThenInclude(x => x.Fund)
            .SingleOrDefaultAsync(x => x.IncomeId == transaction.Id, cancellationToken);
        allocation?.FollowIncome(transaction);

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateIncomeAsync(UpdateIncomeCommand command, CancellationToken cancellationToken)
    {
        var account = await dbContext.GetAsync<Account>(command.AccountId, cancellationToken);

        var transaction = await dbContext.GetAsync<AccountTransaction>(command.Id, [x => x.Account, x => x.Fund, x => x.InTransfer, x => x.OutTransfer], cancellationToken);

        transaction.Update(account, command.Value, command.Date, command.Title, null);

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
                    .Where(x => x.Budget.LedgerId == account.LedgerId)
                    .Include(x => x.Budget)
                    .ToListAsync(cancellationToken);

                var allocation = Allocation.CreateForIncome(transaction, command.Allocations, funds);

                await dbContext.AddAsync(allocation, cancellationToken);
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateInitialBalanceAsync(UpdateInitialBalanceCommand command, CancellationToken cancellationToken)
    {
        var initialBalance = await dbContext.AccountTransactions
            .Include(x => x.Account)
            .SingleOrDefaultAsync(x => x.AccountId == command.AccountId && x.IsInitial, cancellationToken)
            ?? throw new NotFoundException($"Initial balance of account {command.AccountId} not found.");

        initialBalance.UpdateInitialBalance(command.Value, command.Title);

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateCurrentUserPreferencesAsync(UpdateUserPreferencesCommand command, CancellationToken cancellationToken)
    {
        var user = await dbContext.GetAsync<User>(currentUser.UserId, cancellationToken);

        user.Preferences = UserPreferences.Create(command.Theme, command.DateFormat, command.DefaultCurrency, command.FavoriteCurrencies, command.Language, command.Dashboard);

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
            IsArchived = account.IsArchived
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
            transaction.FundId);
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
            .Where(x => x.LedgerId == query.LedgerId)
            .ToListAsync(cancellationToken);

        var fundNames = await dbContext.Funds
            .Where(x => x.Budget.LedgerId == query.LedgerId)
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

    public async Task<BudgetDTO> GetBudgetAsync(GetBudgetQuery query, CancellationToken cancellationToken)
    {
        var budget = await dbContext.Budgets
            .AsNoTracking()
            .Where(x => x.Id == query.Id)
            .Select(x => new
            {
                x.Id,
                x.Name,
                Funds = x.Funds.OrderBy(f => f.Sequence).Select(f => new { f.Id, f.Name, f.IsArchived, IsUsed = f.AllocationSteps.Any() || f.Expenses.Any() }).ToList()
            })
            .SingleOrDefaultAsync(cancellationToken) ?? throw new NotFoundException($"Budget {query.Id} not found.");

        var fundBalances = BalanceRows.ToBalances(await FundMovement.Create(dbContext)
            .AsNoTracking()
            .Where(x => x.BudgetId == query.Id)
            .GroupBy(x => new { x.FundId, x.Currency })
            .Select(g => new BalanceRow(g.Key.FundId, g.Key.Currency, g.Sum(x => x.Amount)))
            .ToArrayAsync(cancellationToken));

        return BalanceRows.ToBudget(budget.Id, budget.Name, budget.Funds.Select(f => (f.Id, f.Name, f.IsArchived, f.IsUsed)), fundBalances);
    }

    public async Task<CurrentUserDTO> GetCurrentUserAsync(CancellationToken cancellationToken)
    {
        var user = await dbContext.GetAsync<User>(currentUser.UserId, cancellationToken);
        return ToCurrentUser(user);
    }

    public async Task<LedgerFeedDTO> GetLedgerFeedAsync(GetLedgerFeedQuery query, CancellationToken cancellationToken)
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
               cf."BudgetId" AS "BudgetId",
               cb."Name" AS "BudgetName",
               t."FundId" AS "FundId",
               cf."Name" AS "FundName",
               t."Amount",
               t."Currency",
               NULL::numeric AS "ReceivedAmount",
               NULL::text AS "ReceivedCurrency",
               t."IsInitial"
        FROM "AccountTransactions" t
        JOIN "Accounts" a ON a."Id" = t."AccountId"
        LEFT JOIN "Funds" cf ON cf."Id" = t."FundId"
        LEFT JOIN "Budgets" cb ON cb."Id" = cf."BudgetId"
        WHERE a."LedgerId" = @feed_ledger_id AND t."Amount" <> 0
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
               NULL, NULL, NULL, NULL,
               -e."Amount",
               e."Currency",
               CASE WHEN e."Currency" <> i."Currency" THEN i."Amount" END,
               CASE WHEN e."Currency" <> i."Currency" THEN i."Currency" END,
               FALSE
        FROM "AccountTransfers" tr
        JOIN "AccountTransactions" e ON e."Id" = tr."ExpenseId"
        JOIN "Accounts" ea ON ea."Id" = e."AccountId"
        JOIN "AccountTransactions" i ON i."Id" = tr."IncomeId"
        JOIN "Accounts" ia ON ia."Id" = i."AccountId"
        WHERE ea."LedgerId" = @feed_ledger_id
        UNION ALL
        SELECT al."Id",
               4,
               al."Date",
               al."CreatedAt",
               al."Title",
               NULL, NULL, NULL, NULL,
               NULL::uuid,
               s."BudgetNames",
               NULL::uuid,
               s."FundNames",
               s."Amount",
               al."Currency",
               NULL, NULL,
               al."IsInitial"
        FROM "Allocations" al
        JOIN LATERAL (
            SELECT SUM(f."Amount") AS "Amount",
                   string_agg(DISTINCT b."Name", ', ') AS "BudgetNames",
                   string_agg(DISTINCT fu."Name", ', ') AS "FundNames"
            FROM "FundTransactions" f
            JOIN "Funds" fu ON fu."Id" = f."FundId"
            JOIN "Budgets" b ON b."Id" = fu."BudgetId"
            WHERE f."AllocationId" = al."Id") s ON TRUE
        WHERE al."LedgerId" = @feed_ledger_id AND al."IncomeId" IS NULL AND s."Amount" IS NOT NULL
        """;
        var rows = dbContext.Database.SqlQueryRaw<FeedRow>(sql, new NpgsqlParameter("feed_ledger_id", query.LedgerId));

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
        if (filters.BudgetId is not null || filters.FundId is not null)
        {
            var linked = dbContext.FundTransactions.AsQueryable();
            if (filters.BudgetId is not null)
            {
                linked = linked.Where(f => f.Fund.BudgetId == filters.BudgetId);
            }
            if (filters.FundId is not null)
            {
                linked = linked.Where(f => f.FundId == filters.FundId);
            }

            rows = rows.Where(x =>
                (x.FundId != null && (filters.BudgetId == null || x.BudgetId == filters.BudgetId) && (filters.FundId == null || x.FundId == filters.FundId))
                || linked.Any(f => (f.Allocation.IncomeId ?? f.AllocationId) == x.Id));
        }

        if (!string.IsNullOrWhiteSpace(filters.Search))
        {
            var search = filters.Search.Trim().ToLower();
#pragma warning disable CA1862 // EF cannot translate StringComparison to SQL
            rows = rows.Where(x =>
                x.Title!.ToLower().Contains(search)
                || x.AccountName!.ToLower().Contains(search)
                || x.TargetAccountName!.ToLower().Contains(search)
                || x.BudgetName!.ToLower().Contains(search)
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
                    FundTransaction = new LedgerFeedFundTransactionDTO(x.Id, x.FundId, x.Fund.Name, x.Fund.BudgetId, x.Fund.Budget.Name, new Money(x.Amount, x.Allocation.Currency))
                })
                .ToArrayAsync(cancellationToken))
            .ToLookup(x => x.ItemId, x => x.FundTransaction);

        var items = page.Select(row =>
        {
            var fundTransactions = fundTransactionsByItem[row.Id];
            return new LedgerFeedItemDTO(
                row.Id,
                (FeedItemType)row.Type,
                row.Date,
                row.Title,
                row.AccountId,
                row.AccountName,
                row.TargetAccountId,
                row.TargetAccountName,
                row.BudgetId,
                row.BudgetName,
                row.FundId,
                row.FundName,
                new Money(row.Amount, row.Currency),
                row.ReceivedAmount is { } received && row.ReceivedCurrency is { } currency ? new Money(received, currency) : null,
                row.IsInitial,
                (FeedItemType)row.Type == FeedItemType.Income ? fundTransactions.Sum(x => x.Value.Amount) : 0,
                fundTransactions);
        });

        return new LedgerFeedDTO(items, total, filters.Offset, filters.Limit);
    }

    public async Task<LedgerDTO> GetLedgerAsync(GetLedgerQuery query, CancellationToken cancellationToken)
    {
        var ledger = await dbContext.Ledgers
            .AsNoTracking()
            .Where(x => x.Id == query.Id)
            .Select(x => new
            {
                x.Id,
                x.Name,
                Accounts = x.Accounts
                    .OrderBy(a => a.Sequence)
                    .ThenBy(a => a.Name)
                    .Select(a => new { a.Id, a.Name, a.IsArchived })
                    .ToList(),
                Budgets = x.Budgets
                    .OrderBy(b => b.Sequence)
                    .ThenBy(b => b.Name)
                    .Select(b => new
                    {
                        b.Id,
                        b.Name,
                        Funds = b.Funds.OrderBy(f => f.Sequence).Select(f => new { f.Id, f.Name, f.IsArchived, IsUsed = f.AllocationSteps.Any() || f.Expenses.Any() }).ToList()
                    })
                    .ToList()
            })
            .SingleOrDefaultAsync(cancellationToken) ?? throw new NotFoundException($"Ledger {query.Id} not found.");


        var accountBalances = BalanceRows.ToBalances(await dbContext.AccountTransactions
            .AsNoTracking()
            .Where(x => x.Account.LedgerId == query.Id)
            .GroupBy(x => new { x.AccountId, x.Value.Currency })
            .Select(g => new BalanceRow(g.Key.AccountId, g.Key.Currency, g.Sum(x => x.Value.Amount)))
            .ToArrayAsync(cancellationToken));

        var fundBalances = BalanceRows.ToBalances(await FundMovement.Create(dbContext)
            .AsNoTracking()
            .Where(x => x.LedgerId == query.Id)
            .GroupBy(x => new { x.FundId, x.Currency })
            .Select(g => new BalanceRow(g.Key.FundId, g.Key.Currency, g.Sum(x => x.Amount)))
            .ToArrayAsync(cancellationToken));

        var accounts = ledger.Accounts
            .Select(a => new AccountDTO
            {
                Id = a.Id,
                Balance = BalanceRows.BalanceOf(accountBalances, a.Id),
                Name = a.Name,
                IsArchived = a.IsArchived
            })
            .ToArray();

        var budgets = ledger.Budgets
            .Select(b => BalanceRows.ToBudget(b.Id, b.Name, b.Funds.Select(f => (f.Id, f.Name, f.IsArchived, f.IsUsed)), fundBalances))
            .ToArray();

        return new LedgerDTO
        {
            Id = ledger.Id,
            Name = ledger.Name,
            Accounts = accounts,
            Budgets = budgets,
            Balance = Balance.Sum(accounts.Select(x => x.Balance))
        };
    }

    public async Task<IEnumerable<LedgerListItemDTO>> GetCurrentUserLedgersAsync(GetLedgersQuery query, CancellationToken cancellationToken)
    {
        var ledgers = await dbContext.Ledgers
            .AsNoTracking()
            .Where(x => x.OwnerId == currentUser.UserId)
            .OrderBy(x => x.Name)
            .Select(x => new { x.Id, x.Name })
            .ToArrayAsync(cancellationToken);

        var totals = (await dbContext.AccountTransactions
                .AsNoTracking()
                .Where(x => x.Account.Ledger.OwnerId == currentUser.UserId)
                .GroupBy(x => new { x.Account.LedgerId, x.Value.Currency })
                .Select(g => new { g.Key.LedgerId, g.Key.Currency, Amount = g.Sum(x => x.Value.Amount) })
                .ToArrayAsync(cancellationToken))
            .ToLookup(x => x.LedgerId);

        return [.. ledgers.Select(x => new LedgerListItemDTO
        {
            Id = x.Id,
            Name = x.Name,
            Balance = new Balance(totals[x.Id].Select(t => new Money(t.Amount, t.Currency)))
        })];
    }

    public async Task<LedgerStatisticsDTO> GetLedgerStatisticsAsync(GetLedgerStatisticsQuery query, CancellationToken cancellationToken)
    {
        var ledgerId = query.LedgerId;
        var filters = query.Filters;

        var structure = await dbContext.Ledgers
            .AsNoTracking()
            .Where(x => x.Id == ledgerId)
            .Select(x => new
            {
                Accounts = x.Accounts
                    .OrderBy(a => a.Sequence)
                    .ThenBy(a => a.Name)
                    .Select(a => new { a.Id, a.Name, a.IsArchived })
                    .ToList(),
                Budgets = x.Budgets
                    .OrderBy(b => b.Sequence)
                    .ThenBy(b => b.Name)
                    .Select(b => new
                    {
                        b.Id,
                        b.Name,
                        Funds = b.Funds
                            .OrderBy(f => f.Sequence)
                            .Select(f => new { f.Id, f.Name, f.IsArchived })
                            .ToList()
                    })
                    .ToList()
            })
            .SingleOrDefaultAsync(cancellationToken) ?? throw new NotFoundException($"Ledger {ledgerId} not found.");


        var transactions = dbContext.AccountTransactions.AsNoTracking()
            .Where(x => x.Account.LedgerId == ledgerId)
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
            .Where(x => x.LedgerId == ledgerId && x.Amount != 0)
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

        static bool IsEmpty(LedgerStatisticsDTO.FundFlow flow)
            => flow is { Allocated: 0, Spent: 0, NetChange: 0, Ending: 0 };

        static Dictionary<string, LedgerStatisticsDTO.FundFlow> SumFlows(IEnumerable<Dictionary<string, LedgerStatisticsDTO.FundFlow>> flows)
            => flows
                .SelectMany(x => x)
                .GroupBy(x => x.Key)
                .Select(g => (Currency: g.Key, Flow: new LedgerStatisticsDTO.FundFlow(
                    g.Sum(x => x.Value.Allocated),
                    g.Sum(x => x.Value.Spent),
                    g.Sum(x => x.Value.NetChange),
                    g.Sum(x => x.Value.Ending))))
                .Where(x => !IsEmpty(x.Flow))
                .ToDictionary(x => x.Currency, x => x.Flow);

        var budgets = structure.Budgets
            .Select(budget =>
            {
                var funds = budget.Funds
                    .Where(f => !f.IsArchived || fundTotalsById.Contains(f.Id))
                    .Select(fund => new LedgerStatisticsDTO.FundStatistics(
                        fund.Id,
                        fund.Name,
                        fundTotalsById[fund.Id]
            .Select(x => (x.Currency, Flow: new LedgerStatisticsDTO.FundFlow(x.Allocated, x.Spent, x.Allocated + x.Spent, x.Ending)))
            .Where(x => !IsEmpty(x.Flow))
            .ToDictionary(x => x.Currency, x => x.Flow)))
                    .ToArray();

                return new LedgerStatisticsDTO.BudgetStatistics(budget.Id, budget.Name, SumFlows(funds.Select(x => x.Flows)), funds);
            })
            .ToArray();

        static Dictionary<string, LedgerStatisticsDTO.Statistics> CreateStatistics(IEnumerable<Aggregate> aggregates, bool isIncome)
            => aggregates
                .Where(x => x.IsIncome == isIncome)
                .ToDictionary(
                    x => x.Currency,
                    x => new LedgerStatisticsDTO.Statistics(x.Total, x.Average, x.Min, x.Max));

        return new LedgerStatisticsDTO
        {
            TotalIncome = CreateStatistics(totals, isIncome: true),
            TotalExpense = CreateStatistics(totals, isIncome: false),
            Accounts = [.. structure.Accounts
                .Where(a => !a.IsArchived || accountTotalsById.Contains(a.Id))
                .Select(account => new LedgerStatisticsDTO.ItemStatistics(
                    Name: account.Name,
                    Income: CreateStatistics(accountTotalsById[account.Id], isIncome: true),
                    Expense: CreateStatistics(accountTotalsById[account.Id], isIncome: false)))],
            FundTotals = SumFlows(budgets.Select(x => x.Totals)),
            Budgets = budgets
        };
    }

    public async Task<UserPreferencesDTO> GetCurrentUserPreferencesAsync(GetUserPreferencesQuery query, CancellationToken cancellationToken)
    {
        var preferences = (await dbContext.GetAsync<User>(currentUser.UserId, cancellationToken)).Preferences;

        return new UserPreferencesDTO(
            preferences.Theme,
            preferences.DateFormat,
            preferences.DefaultCurrency,
            preferences.FavoriteCurrencies,
            preferences.Language,
            preferences.Dashboard);
    }

    public async Task ImportCurrentUserDataAsync(UserData data, CancellationToken cancellationToken)
    {
        var user = await dbContext.GetAsync<User>(currentUser.UserId, cancellationToken);

        user.Preferences = data.Preferences;
        await dbContext.AddRangeAsync(data.Ledgers, cancellationToken);
        await dbContext.AddRangeAsync(data.Transfers, cancellationToken);
        await dbContext.AddRangeAsync(data.Allocations, cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<(string? Name, string Email, UserData Data)> GetCurrentUserDataAsync(CancellationToken cancellationToken)
    {
        // the queries below must see the same data even when the user changes it in another tab
        await using var transaction = await dbContext.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);

        var user = await dbContext.GetAsync<User>(currentUser.UserId, cancellationToken);
        var ledgers = await dbContext.Ledgers.AsNoTracking().AsSplitQuery()
            .Where(x => x.OwnerId == user.Id)
            .OrderBy(x => x.Name).ThenBy(x => x.CreatedAt)
            .Include(x => x.Accounts.OrderBy(a => a.Sequence).ThenBy(a => a.Name)).ThenInclude(x => x.Transactions.OrderBy(t => t.CreatedAt).ThenBy(t => t.Id))
            .Include(x => x.Budgets.OrderBy(b => b.Sequence).ThenBy(b => b.Name)).ThenInclude(x => x.Funds.OrderBy(f => f.Sequence))
            .Include(x => x.AllocationTemplates.OrderBy(t => t.Name)).ThenInclude(x => x.Steps)
            .ToArrayAsync(cancellationToken);
        var transfers = await dbContext.AccountTransfers.AsNoTracking()
            .Include(x => x.Expense.Account).Include(x => x.Income)
            .Where(x => x.Expense.Account.Ledger.OwnerId == user.Id)
            .OrderBy(x => x.CreatedAt).ThenBy(x => x.Id)
            .ToArrayAsync(cancellationToken);
        var allocations = await dbContext.Allocations.AsNoTracking().AsSplitQuery()
            .Include(x => x.Steps).Include(x => x.Transactions.OrderBy(t => t.CreatedAt).ThenBy(t => t.Id))
            .Where(x => x.Ledger.OwnerId == user.Id)
            .OrderBy(x => x.CreatedAt).ThenBy(x => x.Id)
            .ToArrayAsync(cancellationToken);

        return (user.Name, user.Email, new UserData(user.Preferences, ledgers, transfers, allocations));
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

    private async Task DeleteUsersAsync(Guid[] userIds, CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        // Transfers go first: their Restrict keys block the cascade that deletes the rest of the users' data.
        await dbContext.AccountTransfers
            .Where(x => userIds.Contains(x.Expense.Account.Ledger.OwnerId))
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

    public static BudgetDTO ToBudget(
        Guid id,
        string name,
        IEnumerable<(Guid Id, string Name, bool IsArchived, bool IsUsed)> funds,
        Dictionary<Guid, Balance> fundBalances)
    {
        var fundDtos = funds
            .Select(f => new FundDTO
            {
                Id = f.Id,
                Balance = BalanceOf(fundBalances, f.Id),
                Name = f.Name,
                IsArchived = f.IsArchived,
                IsUsed = f.IsUsed
            })
            .ToArray();

        return new BudgetDTO
        {
            Id = id,
            Name = name,
            Funds = fundDtos,
            Balance = Balance.Sum(fundDtos.Select(x => x.Balance))
        };
    }

    public static Balance BalanceOf(Dictionary<Guid, Balance> balances, Guid entityId)
        => balances.TryGetValue(entityId, out var balance) ? balance : new Balance([]);
}

internal sealed class FundMovement
{
    public Guid FundId { get; init; }
    public Guid BudgetId { get; init; }
    public Guid LedgerId { get; init; }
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
                LedgerId = x.Fund.Budget.LedgerId,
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
                    LedgerId = x.Fund.Budget.LedgerId,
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
    public Guid? BudgetId { get; set; }
    public string? BudgetName { get; set; }
    public Guid? FundId { get; set; }
    public string? FundName { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = null!;
    public decimal? ReceivedAmount { get; set; }
    public string? ReceivedCurrency { get; set; }
    public bool IsInitial { get; set; }
}

internal sealed record Aggregate(bool IsIncome, string Currency, decimal Total, decimal Average, decimal Min, decimal Max);

internal sealed record AccountAggregate(Guid AccountId, Aggregate Value);

internal sealed record FundAggregate(Guid FundId, string Currency, decimal Allocated, decimal Spent, decimal Ending);
