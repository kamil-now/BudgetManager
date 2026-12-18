using BudgetManager.Domain;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Enums;
using BudgetManager.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Persistence;

public class AllocationPersistenceTests(ITestOutputHelper testOutputHelper, PersistenceFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    [Fact]
    public async Task Add_WhenAllocationHasSteps_SavesThemWithTheirValues()
    {
        // Arrange
        var seed = await SeedAsync();
        var allocation = Allocation.Create(
            seed.Ledger.Id,
            new Money(100, "EUR"),
            DateTimeOffset.UtcNow,
            [
                new AllocationRule(seed.FundId, 0, AllocationType.Fixed, 30),
                new AllocationRule(seed.FundId, 1, AllocationType.Percent, 50),
                new AllocationRule(seed.FundId, 2, AllocationType.Remainder, 0)
            ]);

        // Act
        var dbContext = GetContext();
        dbContext.Allocations.Add(allocation);
        await dbContext.SaveChangesAsync(CancellationToken.None);

        // Assert
        var steps = await GetContext().AllocationSteps.Where(x => x.AllocationId == allocation.Id).OrderBy(x => x.Sequence).ToArrayAsync();
        steps.Select(x => (x.FundId, x.Sequence, x.Type, x.Value)).ShouldBe([
            (seed.FundId, 0, AllocationType.Fixed, (decimal?)30),
            (seed.FundId, 1, AllocationType.Percent, (decimal?)50),
            (seed.FundId, 2, AllocationType.Remainder, null)]);
    }

    [Fact]
    public async Task Add_WhenStepValueExceedsPrecision_ThrowsException()
    {
        // Arrange
        var seed = await SeedAsync();
        var allocation = Allocation.Create(seed.Ledger.Id, new Money(10, "EUR"), DateTimeOffset.UtcNow, [new AllocationRule(seed.FundId, 0, AllocationType.Fixed, 10)]);
        allocation.Steps.Single().Value = (decimal)Math.Pow(10, Constants.MoneyPrecision - Constants.MoneyDecimalPlaces);

        // Act & Assert
        var other = GetContext();
        other.Allocations.Add(allocation);
        await Should.ThrowAsync<DbUpdateException>(() => other.SaveChangesAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Delete_WhenAllocationHasSteps_DeletesSteps()
    {
        // Arrange
        var seed = await SeedAsync();
        var allocation = Allocation.Create(seed.Ledger.Id, new Money(10, "EUR"), DateTimeOffset.UtcNow, [new AllocationRule(seed.FundId, 0, AllocationType.Fixed, 10)]);
        var dbContext = GetContext();
        dbContext.Allocations.Add(allocation);
        await dbContext.SaveChangesAsync(CancellationToken.None);

        // Act
        var other = GetContext();
        other.Allocations.Remove(await other.Allocations.SingleAsync(x => x.Id == allocation.Id));
        await other.SaveChangesAsync(CancellationToken.None);

        // Assert
        (await GetContext().AllocationSteps.AnyAsync(x => x.AllocationId == allocation.Id)).ShouldBeFalse();
    }

    [Fact]
    public async Task Add_WhenIncomeAlreadyHasAnAllocation_ThrowsException()
    {
        // Arrange
        var seed = await SeedAsync();
        var income = AccountTransaction.Create(seed.AccountId, new Money(100, "EUR"), DateTimeOffset.UtcNow, "Salary");
        var first = Allocation.CreateForIncome(seed.Ledger.Id, income, [new AllocationRule(seed.FundId, 0, AllocationType.Fixed, 10)]);
        var dbContext = GetContext();
        dbContext.AddRange(income, first);
        await dbContext.SaveChangesAsync(CancellationToken.None);

        // Act & Assert
        var other = GetContext();
        other.Allocations.Add(Allocation.CreateForIncome(seed.Ledger.Id, income, [new AllocationRule(seed.FundId, 0, AllocationType.Fixed, 20)]));
        await Should.ThrowAsync<DbUpdateException>(() => other.SaveChangesAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Delete_WhenIncomeHasAnAllocation_DeletesItsSteps()
    {
        // Arrange
        var seed = await SeedAsync();
        var income = AccountTransaction.Create(seed.AccountId, new Money(100, "EUR"), DateTimeOffset.UtcNow, "Salary");
        var allocation = Allocation.CreateForIncome(seed.Ledger.Id, income, [new AllocationRule(seed.FundId, 0, AllocationType.Fixed, 10)]);
        var dbContext = GetContext();
        dbContext.AddRange(income, allocation);
        await dbContext.SaveChangesAsync(CancellationToken.None);

        // Act
        var other = GetContext();
        other.AccountTransactions.Remove(await other.AccountTransactions.SingleAsync(x => x.Id == income.Id));
        await other.SaveChangesAsync(CancellationToken.None);

        // Assert
        var result = GetContext();
        (await result.Allocations.AnyAsync(x => x.Id == allocation.Id)).ShouldBeFalse();
        (await result.AllocationSteps.AnyAsync(x => x.AllocationId == allocation.Id)).ShouldBeFalse();
    }

    [Fact]
    public async Task SaveChanges_WhenTrackedAllocationIsSplitAgain_ReplacesStepsAndRows()
    {
        // Arrange
        var seed = await SeedAsync();
        var allocation = Allocation.Create(seed.Ledger.Id, new Money(100, "EUR"), DateTimeOffset.UtcNow, [new AllocationRule(seed.FundId, 0, AllocationType.Fixed, 100)]);
        var dbContext = GetContext();
        dbContext.Allocations.Add(allocation);
        await dbContext.SaveChangesAsync(CancellationToken.None);

        // Act
        var other = GetContext();
        var tracked = await other.Allocations.Include(x => x.Steps).Include(x => x.Transactions).SingleAsync(x => x.Id == allocation.Id);
        tracked.Split([new AllocationRule(seed.FundId, 0, AllocationType.Percent, 25), new AllocationRule(seed.FundId, 1, AllocationType.Remainder, 0)], 80);
        await other.SaveChangesAsync(CancellationToken.None);

        // Assert
        var result = GetContext();
        (await result.AllocationSteps.Where(x => x.AllocationId == allocation.Id).OrderBy(x => x.Sequence).Select(x => x.Type).ToArrayAsync())
            .ShouldBe([AllocationType.Percent, AllocationType.Remainder]);
        (await result.FundTransactions.Where(x => x.AllocationId == allocation.Id).Select(x => x.Value.Amount).OrderBy(x => x).ToArrayAsync())
            .ShouldBe([20m, 60m]);
    }

    private sealed record Seed(Ledger Ledger, Guid AccountId, Guid FundId);

    private async Task<Seed> SeedAsync()
    {
        var user = new User
        {
            Name = "Test User",
            Email = $"test@email{Guid.NewGuid()}",
            HashedPassword = "Test Hashed Password"
        };
        var ledger = new Ledger { OwnerId = user.Id, Name = $"Ledger {Guid.NewGuid()}" };
        var account = new Account { LedgerId = ledger.Id, Name = $"Account {Guid.NewGuid()}" };
        var budget = new Budget { LedgerId = ledger.Id, Name = $"Budget {Guid.NewGuid()}" };
        var fund = new Fund { BudgetId = budget.Id, Name = $"Fund {Guid.NewGuid()}" };

        var dbContext = GetContext();
        dbContext.AddRange(user, ledger, account, budget, fund);
        await dbContext.SaveChangesAsync(CancellationToken.None);

        return new Seed(ledger, account.Id, fund.Id);
    }
}
