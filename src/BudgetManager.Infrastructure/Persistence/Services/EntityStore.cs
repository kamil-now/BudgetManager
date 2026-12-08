using System.Linq.Expressions;
using BudgetManager.Application.Validators;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BudgetManager.Infrastructure.Persistence.Services;

public class EntityStore(ApplicationDbContext dbContext) : IEntityStore
{
    public async Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new ConflictException(ConcurrencyMessage(ex));
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } unique)
        {
            throw new ConflictException($"The record conflicts with an existing one ({unique.ConstraintName}).");
        }
    }

    private static string ConcurrencyMessage(DbUpdateConcurrencyException ex)
    {
        var entry = ex.Entries.FirstOrDefault();

        if (entry?.Entity is not Entity entity)
            return "The record was modified by another request.";

        return $"{entry.Entity.GetType().Name} {entity.Id} was modified by another request.";
    }

    public async Task<T> RunInTransactionAsync<T>(Func<Task<T>> action, CancellationToken cancellationToken = default)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            var result = await action();
            await transaction.CommitAsync(cancellationToken);
            return result;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public Task RunInTransactionAsync(Func<Task> action, CancellationToken cancellationToken = default)
        => RunInTransactionAsync(async () =>
        {
            await action();
            return true;
        }, cancellationToken);

    public async Task DeleteUserAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        // Bulk deletes skip the change tracker, so children go first; the Restrict keys would refuse any other order.
        // Not for entities with owned Money (AccountTransaction, FundTransaction): they go with their account / fund / allocation.
        await dbContext.AccountTransfers
            .Where(x => x.Income.Account.Ledger.OwnerId == userId || x.Expense.Account.Ledger.OwnerId == userId)
            .ExecuteDeleteAsync(cancellationToken);
        await dbContext.Accounts.Where(x => x.Ledger.OwnerId == userId).ExecuteDeleteAsync(cancellationToken);
        await dbContext.Budgets.Where(x => x.Ledger.OwnerId == userId).ExecuteDeleteAsync(cancellationToken);
        await dbContext.Allocations.Where(x => x.Ledger.OwnerId == userId).ExecuteDeleteAsync(cancellationToken);
        await dbContext.Ledgers.Where(x => x.OwnerId == userId).ExecuteDeleteAsync(cancellationToken);
        await dbContext.Users.Where(x => x.Id == userId).ExecuteDeleteAsync(cancellationToken);

        dbContext.ChangeTracker.Clear();
    }

    public async Task DeleteExpiredSessionsAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        // a bulk delete, so rows another request already deleted do not fail it
        await dbContext.Sessions
            .Where(x => x.UserId == userId && x.ExpiresAt <= now)
            .ExecuteDeleteAsync(cancellationToken);

        dbContext.ChangeTracker.Clear();
    }

    public async Task<T> CreateAsync<T>(T entity, CancellationToken cancellationToken) where T : Entity
    {
        if (entity is null)
        {
            throw new ArgumentNullException(nameof(entity), "Entity cannot be null");
        }

        await dbContext.Set<T>().AddAsync(entity, cancellationToken);

        return entity;
    }

    public async Task<T> GetAsync<T>(Guid id, CancellationToken cancellationToken) where T : Entity
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("ID cannot be empty", nameof(id));
        }

        return await dbContext.Set<T>().FindAsync([id], cancellationToken)
          ?? throw new NotFoundException($"Entity of type '{typeof(T).Name}' with ID '{id}' not found.");
    }

    public async Task<T> GetAsync<T>(Guid id, IEnumerable<Expression<Func<T, object>>> includes, CancellationToken cancellationToken) where T : Entity
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("ID cannot be empty", nameof(id));
        }

        var query = includes.Aggregate(dbContext.Set<T>().AsQueryable(), (current, include) => current.Include(include));

        return await query.SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
          ?? throw new NotFoundException($"Entity of type '{typeof(T).Name}' with ID '{id}' not found.");
    }

    public async Task<IEnumerable<T>> GetAsync<T>(Expression<Func<T, bool>> predicate, CancellationToken cancellationToken) where T : Entity
    {
        ArgumentNullException.ThrowIfNull(predicate);

        return await dbContext.Set<T>()
            .Where(predicate)
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> ExistsAsync<T>(Expression<Func<T, bool>> predicate, CancellationToken cancellationToken) where T : Entity
    {
        ArgumentNullException.ThrowIfNull(predicate);

        return await dbContext.Set<T>().AnyAsync(predicate, cancellationToken);
    }

    public async Task DeleteAsync<T>(Guid id, CancellationToken cancellationToken = default) where T : Entity
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("ID cannot be empty", nameof(id));
        }

        var entity = await GetAsync<T>(id, cancellationToken);
        dbContext.Set<T>().Remove(entity);
    }
}
