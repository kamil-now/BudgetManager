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
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new ConflictException("The record conflicts with an existing one.");
        }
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

    public async Task<T> CreateAsync<T>(T entity, CancellationToken cancellationToken) where T : Entity
    {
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

    public async Task<T> GetAsync<T>(Guid id, IEnumerable<Expression<Func<T, object?>>> includes, CancellationToken cancellationToken) where T : Entity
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

    public async Task<IReadOnlyList<T>> GetAsync<T>(Expression<Func<T, bool>> predicate, IEnumerable<Expression<Func<T, object?>>> includes, CancellationToken cancellationToken) where T : Entity
    {
        return await includes
            .Aggregate(dbContext.Set<T>().AsQueryable(), (current, include) => current.Include(include))
            .Where(predicate)
            .ToListAsync(cancellationToken);
    }

    public async Task<decimal> SumAsync<T>(Expression<Func<T, bool>> predicate, Expression<Func<T, decimal>> selector, CancellationToken cancellationToken) where T : Entity
        => await dbContext.Set<T>().Where(predicate).SumAsync(selector, cancellationToken);

    public async Task<bool> ExistsAsync<T>(Expression<Func<T, bool>> predicate, CancellationToken cancellationToken) where T : Entity
    {
        ArgumentNullException.ThrowIfNull(predicate);

        return await dbContext.Set<T>().AnyAsync(predicate, cancellationToken);
    }

    public async Task DeleteAsync<T>(Guid id, CancellationToken cancellationToken = default) where T : Entity
    {
        var entity = await GetAsync<T>(id, cancellationToken);
        dbContext.Set<T>().Remove(entity);
    }

    public async Task ExecuteDeleteAsync<T>(Expression<Func<T, bool>> predicate, CancellationToken cancellationToken) where T : Entity
    {
        await dbContext.Set<T>().Where(predicate).ExecuteDeleteAsync(cancellationToken);

        dbContext.ChangeTracker.Clear();
    }

    private static string ConcurrencyMessage(DbUpdateConcurrencyException ex)
    {
        var entry = ex.Entries?[0];

        if (entry?.Entity is not Entity entity)
            return "The record was modified by another request.";

        return $"{entry.Entity.GetType().Name} {entity.Id} was modified by another request.";
    }
}
