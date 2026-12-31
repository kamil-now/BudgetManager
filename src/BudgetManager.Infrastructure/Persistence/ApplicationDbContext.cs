using System.Linq.Expressions;
using BudgetManager.Application.Validators;
using BudgetManager.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BudgetManager.Infrastructure.Persistence;

public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : DbContext(options)
{
    public DbSet<User> Users { get; set; }
    public DbSet<Budget> Budgets { get; set; }
    public DbSet<Account> Accounts { get; set; }
    public DbSet<AccountTransaction> AccountTransactions { get; set; }
    public DbSet<AccountTransfer> AccountTransfers { get; set; }
    public DbSet<Fund> Funds { get; set; }
    public DbSet<AllocationTemplate> AllocationTemplates { get; set; }
    public DbSet<AllocationTemplateStep> AllocationTemplateSteps { get; set; }
    public DbSet<FundTransaction> FundTransactions { get; set; }
    public DbSet<Allocation> Allocations { get; set; }
    public DbSet<AllocationStep> AllocationSteps { get; set; }
    public DbSet<Position> Positions { get; set; }
    public DbSet<Session> Sessions { get; set; }
    public DbSet<DemoUser> DemoUsers { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);
    }

    public async Task<T> GetAsync<T>(Guid id, CancellationToken cancellationToken) where T : Entity
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("ID cannot be empty", nameof(id));
        }

        return await Set<T>().FindAsync([id], cancellationToken)
          ?? throw new NotFoundException($"Entity of type '{typeof(T).Name}' with ID '{id}' not found.");
    }

    public async Task<T> GetAsync<T>(Guid id, IEnumerable<Expression<Func<T, object?>>> includes, CancellationToken cancellationToken) where T : Entity
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("ID cannot be empty", nameof(id));
        }

        var query = includes.Aggregate(Set<T>().AsQueryable(), (current, include) => current.Include(include));

        return await query.SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
          ?? throw new NotFoundException($"Entity of type '{typeof(T).Name}' with ID '{id}' not found.");
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        StampTimestamps();

        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        StampTimestamps();

        try
        {
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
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

    private static string ConcurrencyMessage(DbUpdateConcurrencyException ex)
    {
        var entry = ex.Entries?[0];

        if (entry?.Entity is not Entity entity)
            return "The record was modified by another request.";

        return $"{entry.Entity.GetType().Name} {entity.Id} was modified by another request.";
    }

    private void StampTimestamps()
    {
        foreach (var entry in ChangeTracker.Entries<Entity>())
        {
            switch (entry.State)
            {
                case EntityState.Added when entry.Entity.CreatedAt == default:
                    entry.Entity.CreatedAt = DateTimeOffset.UtcNow;
                    break;

                case EntityState.Modified:
                    entry.Entity.UpdatedAt = DateTimeOffset.UtcNow;
                    break;
            }
        }
    }
}
