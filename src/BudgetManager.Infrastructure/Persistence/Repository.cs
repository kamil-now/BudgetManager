using BudgetManager.Application.Commands;
using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Models;
using BudgetManager.Application.Queries;
using BudgetManager.Application.Services;
using BudgetManager.Application.Validators;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Models;
using Microsoft.EntityFrameworkCore;

namespace BudgetManager.Infrastructure.Persistence;

public sealed class Repository(
    ApplicationDbContext dbContext,
    ICurrentUserService currentUser,
    IPasswordHasher passwordHasher,
    ISessionTokenGenerator sessionTokenGenerator
    ) : IRepository
{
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

        var allocation = Allocation.Create(command.LedgerId, total, command.Date, command.Title, command.Steps.Select(x => x.ToStep()), funds);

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

        var template = ledger.AddAllocationTemplate(command.Name, command.Steps.Select(x => x.ToStep()), funds);

        await dbContext.AddAsync(template, cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);

        return template.Id;
    }

    public async Task<Guid> CreateBudgetAsync(CreateBudgetCommand command, CancellationToken cancellationToken)
    {
        var ledger = await dbContext.GetAsync<Ledger>(command.LedgerId, [x => x.AllocationTemplates], cancellationToken);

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
        var fund = await dbContext.GetAsync<Fund>(command.FundId, cancellationToken);

        var transaction = AccountTransaction.Create(account, command.Value, command.Date, command.Title, fund);

        await dbContext.AddAsync(transaction, cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);

        return transaction.Id;
    }

    public async Task<Guid> CreateIncomeAsync(CreateIncomeCommand command, CancellationToken cancellationToken)
    {
        var account = await dbContext.GetAsync<Account>(command.AccountId, cancellationToken);

        var transaction = AccountTransaction.Create(account, command.Value, command.Date, command.Title);

        var funds = await dbContext.Funds
            .Where(x => x.Budget.LedgerId == account.LedgerId)
            .Include(x => x.Budget)
            .ToListAsync(cancellationToken);

        var allocation = Allocation.CreateForIncome(transaction, command.Allocations.Select(x => x.ToStep()), funds);

        await dbContext.AddAsync(allocation, cancellationToken);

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
            Email = command.Email.Normalize(),
            HashedPassword = passwordHasher.Hash(command.Password),
            Preferences = command.Preferences?.ToPreferences() ?? new UserPreferences(),
        };
        await dbContext.AddAsync(user, cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);

        return user.Id;
    }

    public async Task DeleteAccountTransactionAsync(DeleteAccountTransactionCommand command, CancellationToken cancellationToken)
    {
        var transaction = await dbContext.GetAsync<AccountTransaction>(command.Id, [x => x.InTransfer, x => x.OutTransfer], cancellationToken);

        transaction.EnsureDeletable();

        dbContext.Remove(transaction);

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteAccountTransferAsync(DeleteAccountTransferCommand command, CancellationToken cancellationToken)
    {
        var transfer = await dbContext.GetAsync<AccountTransfer>(command.Id, [x => x.Expense, x => x.Income], cancellationToken);

        dbContext.Remove(transfer.Income);
        dbContext.Remove(transfer.Expense);
        dbContext.Remove(transfer);

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteAllocationAsync(DeleteAllocationCommand command, CancellationToken cancellationToken)
    {
        var allocation = await dbContext.GetAsync<Allocation>(command.Id, cancellationToken);

        allocation.EnsureNotOfIncome();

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

        dbContext.Remove(user);

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<SessionDTO?> TryLoginAsync(LoginCommand command, CancellationToken cancellationToken)
    {
        var user = await dbContext.Users.SingleOrDefaultAsync(x => x.Email == command.Email, cancellationToken);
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
        var token = sessionTokenGenerator.Generate();
        var expiresAt = now + sessionTokenGenerator.Lifetime;

        var openSessions = await dbContext.Sessions
            .Where(x => x.UserId == user.Id && x.ExpiresAt <= now)
            .ToListAsync(cancellationToken);

        dbContext.RemoveRange(openSessions);

        var newSession = new Session
        {
            UserId = user.Id,
            TokenHash = sessionTokenGenerator.Hash(token),
            ExpiresAt = expiresAt,
        };

        dbContext.Add(newSession);

        await dbContext.SaveChangesAsync(cancellationToken);

        return new SessionDTO(token, expiresAt, user.Id, await GetCurrentUserAsync(cancellationToken));
    }

    public async Task LogoutAsync(LogoutCommand command, CancellationToken cancellationToken)
    {
        var hash = sessionTokenGenerator.Hash(command.SessionToken);
        var session = await dbContext.Sessions.SingleOrDefaultAsync(x => x.TokenHash == hash, cancellationToken);
        if (session == null)
        {
            return;
        }

        dbContext.Remove(session);

        await dbContext.SaveChangesAsync(cancellationToken);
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
        var transfer = await dbContext.GetAsync<AccountTransfer>(command.Id, [x => x.Expense, x => x.Income], cancellationToken);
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

        allocation.Update(new Money(command.Amount, command.Currency), command.Date, command.Title, command.Steps.Select(x => x.ToStep()), funds);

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

        ledger.UpdateAllocationTemplate(template, command.Name, command.Steps.Select(x => x.ToStep()), funds);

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
        var transfer = await dbContext.GetAsync<AccountTransfer>(command.Id, [x => x.Expense, x => x.Income], cancellationToken);
        var source = await dbContext.GetAsync<Account>(command.AccountId, cancellationToken);
        var target = await dbContext.GetAsync<Account>(command.TargetAccountId ?? command.AccountId, cancellationToken);

        transfer.UpdateExchange(source, target, command.Sell, command.Buy, command.Date, command.Title);

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateExpenseAsync(UpdateExpenseCommand command, CancellationToken cancellationToken)
    {
        var transaction = await dbContext.GetAsync<AccountTransaction>(command.Id, [x => x.Account, x => x.InTransfer, x => x.OutTransfer], cancellationToken);

        var account = await dbContext.GetAsync<Account>(command.AccountId, cancellationToken);

        var fund = await dbContext.GetAsync<Fund>(command.FundId, [x => x.Budget], cancellationToken);

        transaction.Update(account, command.Value, command.Date, command.Title, fund);

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateIncomeAsync(UpdateIncomeCommand command, CancellationToken cancellationToken)
    {
        var account = await dbContext.GetAsync<Account>(command.AccountId, cancellationToken);

        var transaction = AccountTransaction.Create(account, command.Value, command.Date, command.Title);

        var funds = await dbContext.Funds
            .Where(x => x.Budget.LedgerId == account.LedgerId)
            .Include(x => x.Budget)
            .ToListAsync(cancellationToken);

        var allocation = Allocation.CreateForIncome(transaction, command.Allocations.Select(x => x.ToStep()), funds);

        await dbContext.AddAsync(allocation, cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);

        return transaction.Id;
    }

    public Task UpdateUserPreferencesAsync(UpdateUserPreferencesCommand command, CancellationToken cancellationToken)
    {
        throw new NotImplementedException();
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

    public async Task<CurrentUserDTO> GetCurrentUserAsync(CancellationToken cancellationToken)
    {
        var user = await dbContext.GetAsync<User>(currentUser.UserId, cancellationToken);
        return new(user.Name ?? user.Email, user.Email);
    }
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
        IEnumerable<(Guid Id, string Name, bool IsArchived, bool HasAllocations)> funds,
        Dictionary<Guid, Balance> fundBalances)
    {
        var fundDtos = funds
            .Select(f => new FundDTO
            {
                Id = f.Id,
                Balance = BalanceOf(fundBalances, f.Id),
                Name = f.Name,
                IsArchived = f.IsArchived,
                HasAllocations = f.HasAllocations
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

