using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Enums;
using BudgetManager.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Persistence;

public class FundTransactionPersistenceTests(ITestOutputHelper testOutputHelper, PersistenceFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    [Fact]
    public async Task Delete_WhenIncomeIsAllocated_DeletesItsAllocationAndRows()
    {
        // Arrange
        var seed = await SeedAsync();

        // Act
        var other = GetContext();
        other.AccountTransactions.Remove(await other.AccountTransactions.SingleAsync(x => x.Id == seed.Income.Id));
        await other.SaveChangesAsync(CancellationToken.None);

        // Assert
        var result = GetContext();
        (await result.Allocations.AnyAsync(x => x.Id == seed.IncomeAllocation.Id)).ShouldBeFalse();
        (await result.FundTransactions.AnyAsync(x => x.AllocationId == seed.IncomeAllocation.Id)).ShouldBeFalse();
        (await result.FundTransactions.AnyAsync(x => x.Id == seed.Allocation.Transactions.Single().Id)).ShouldBeTrue();
    }

    [Fact]
    public async Task Delete_WhenAllocationHasRows_DeletesRows()
    {
        // Arrange
        var seed = await SeedAsync();

        // Act
        var other = GetContext();
        other.Allocations.Remove(await other.Allocations.SingleAsync(x => x.Id == seed.Allocation.Id));
        await other.SaveChangesAsync(CancellationToken.None);

        // Assert
        var result = GetContext();
        (await result.FundTransactions.AnyAsync(x => x.AllocationId == seed.Allocation.Id)).ShouldBeFalse();
        (await result.FundTransactions.AnyAsync(x => x.Id == seed.IncomeAllocation.Transactions.Single().Id)).ShouldBeTrue();
    }

    [Fact]
    public async Task Add_WhenAllocationIsOfAnIncome_SavesLinkToIt()
    {
        // Arrange & Act
        var seed = await SeedAsync();

        // Assert
        var result = GetContext();
        (await result.Allocations.SingleAsync(x => x.Id == seed.IncomeAllocation.Id)).IncomeId.ShouldBe(seed.Income.Id);
    }

    [Fact]
    public async Task Add_WhenExpenseIsPaidFromFund_SavesTheFundOnIt()
    {
        // Arrange & Act
        var seed = await SeedAsync();

        // Assert
        var saved = await GetContext().AccountTransactions.SingleAsync(x => x.Id == seed.Expense.Id);
        saved.FundId.ShouldBe(seed.FundId);
    }

    [Fact]
    public async Task Add_WhenInAllocation_SavesLinkToIt()
    {
        // Arrange
        var seed = await SeedAsync();
        var date = new DateTimeOffset(2026, 2, 1, 0, 0, 0, TimeSpan.Zero);
        var allocation = Allocation.Create(seed.Ledger.Id, new Money(15, "EUR"), date, [new AllocationRule(seed.FundId, 0, AllocationType.Fixed, 15)]);

        // Act
        var dbContext = GetContext();
        dbContext.Allocations.Add(allocation);
        await dbContext.SaveChangesAsync(CancellationToken.None);

        // Assert
        var saved = await GetContext().FundTransactions.SingleAsync(x => x.AllocationId == allocation.Id);
        saved.ShouldSatisfyAllConditions(
            x => x.Value.ShouldBe(new Money(15, "EUR")),
            x => x.Date.ShouldBe(date));
    }

    [Fact]
    public async Task Add_WhenAllocationDoesNotExist_ThrowsException()
    {
        // Arrange
        var seed = await SeedAsync();

        // Act & Assert
        var other = GetContext();
        other.FundTransactions.Add(new FundTransaction
        {
            FundId = seed.FundId,
            Value = new Money(1, "EUR"),
            AllocationId = Guid.NewGuid()
        });
        await Should.ThrowAsync<DbUpdateException>(() => other.SaveChangesAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Add_WhenAddedThroughLedgerGraph_InsertsInitialAllocation()
    {
        // Arrange
        var user = new User
        {
            Name = "Test User",
            Email = $"test@email{Guid.NewGuid()}",
            HashedPassword = "Test Hashed Password"
        };
        var ledger = new Ledger { OwnerId = user.Id, Name = $"Ledger {Guid.NewGuid()}" };
        var budget = new Budget { LedgerId = ledger.Id, Name = "Budget" };
        budget.AddFund("Food");
        var fund = budget.Funds.Single();
        ledger.Budgets.Add(budget);
        var allocation = Allocation.CreateInitial(ledger.Id, "EUR", [new FundAmount(fund.Id, 60)]);

        // Act
        var dbContext = GetContext();
        dbContext.AddRange(user, ledger, allocation);
        await dbContext.SaveChangesAsync(CancellationToken.None);

        // Assert
        var result = GetContext();
        (await result.FundTransactions.SingleAsync(x => x.FundId == fund.Id)).Value.ShouldBe(new Money(60, "EUR"));
        (await result.Allocations.SingleAsync(x => x.Id == allocation.Id)).IsInitial.ShouldBeTrue();
    }

    private sealed record Seed(
        Ledger Ledger,
        Guid FundId,
        AccountTransaction Income,
        Allocation IncomeAllocation,
        AccountTransaction Expense,
        Allocation Allocation);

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
        var income = AccountTransaction.Create(account.Id, new Money(100, "EUR"), DateTimeOffset.UtcNow, "Salary");
        var incomeAllocation = Allocation.CreateForIncome(ledger.Id, income, [new AllocationRule(fund.Id, 0, AllocationType.Fixed, 40)]);
        var expense = AccountTransaction.Create(account.Id, new Money(-20, "EUR"), DateTimeOffset.UtcNow, "Food", fund.Id);
        var allocation = Allocation.Create(ledger.Id, new Money(10, "EUR"), DateTimeOffset.UtcNow, [new AllocationRule(fund.Id, 0, AllocationType.Fixed, 10)]);

        var dbContext = GetContext();
        dbContext.AddRange(user, ledger, account, budget, fund, income, incomeAllocation, expense, allocation);
        await dbContext.SaveChangesAsync(CancellationToken.None);

        return new Seed(ledger, fund.Id, income, incomeAllocation, expense, allocation);
    }
}
