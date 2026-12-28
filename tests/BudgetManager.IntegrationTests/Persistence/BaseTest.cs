using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Models;
using BudgetManager.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Xunit.Abstractions;
using Xunit.Microsoft.DependencyInjection.Abstracts;

namespace BudgetManager.IntegrationTests.Persistence;

public abstract class BaseTest(ITestOutputHelper testOutputHelper, PersistenceFixture fixture) : TestBed<PersistenceFixture>(testOutputHelper, fixture)
{
    protected static readonly DateTimeOffset Date = new(2026, 3, 1, 0, 0, 0, TimeSpan.Zero);

    public ApplicationDbContext GetContext()
    {
        var scope = _fixture.GetServiceProvider(_testOutputHelper).CreateScope();
        var dbContext = scope.ServiceProvider.GetService<ApplicationDbContext>()
          ?? throw new InvalidOperationException($"{nameof(ApplicationDbContext)} is not registered in the service collection.");

        dbContext.Database.EnsureCreated();

        return dbContext;
    }

    protected static User NewUser() => new()
    {
        Name = "Test User",
        Email = $"test@email{Guid.NewGuid()}",
        HashedPassword = "Test Hashed Password"
    };

    protected static Budget NewBudget(Guid ownerId) => Budget.Create(
        ownerId,
        $"Budget {Guid.NewGuid()}",
        [("Cash", new Money(0, "EUR")), ("Card", new Money(0, "EUR"))],
        ["Food"]);

    /// <summary>
    /// A budget with accounts Cash and Card and the fund Food, tracked by <paramref name="dbContext"/>.
    /// </summary>
    protected static async Task<Budget> SeedBudgetAsync(ApplicationDbContext dbContext)
    {
        var user = NewUser();
        var budget = NewBudget(user.Id);
        dbContext.AddRange(user, budget);
        await dbContext.SaveChangesAsync(CancellationToken.None);
        return budget;
    }

    protected static Account AccountOf(Budget budget, string name = "Cash") => budget.Accounts.Single(x => x.Name == name);

    protected static Fund FundOf(Budget budget) => budget.Funds.Single();
}
