using BudgetManager.Application.Models;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Enums;
using BudgetManager.Domain.Models;
using BudgetManager.Infrastructure.Persistence;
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
        var dbContext = GetContext();
        var ledger = await SeedLedgerAsync(dbContext);
        var fund = FundOf(ledger);
        var allocation = Allocation.Create(
            ledger.Id,
            new Money(100, "EUR"),
            Date,
            null,
            [
                new AllocationStepDTO(fund.Id, 0, AllocationStepType.Fixed, 30),
                new AllocationStepDTO(fund.Id, 1, AllocationStepType.Percent, 50),
                new AllocationStepDTO(fund.Id, 2, AllocationStepType.Remainder, null)
            ],
            [fund]);

        // Act
        dbContext.Allocations.Add(allocation);
        await dbContext.SaveChangesAsync(CancellationToken.None);

        // Assert
        var steps = await GetContext().AllocationSteps.Where(x => x.AllocationId == allocation.Id).OrderBy(x => x.Sequence).ToArrayAsync();
        steps.Select(x => (x.FundId, x.Sequence, x.Type, x.Value)).ShouldBe([
            (fund.Id, 0, AllocationStepType.Fixed, 30m),
            (fund.Id, 1, AllocationStepType.Percent, 50m),
            (fund.Id, 2, AllocationStepType.Remainder, null)]);
    }

    [Fact]
    public async Task Add_WhenAmountExceedsPrecision_ThrowsException()
    {
        // Arrange
        var dbContext = GetContext();
        var ledger = await SeedLedgerAsync(dbContext);
        var tooLargeAmount = (decimal)Math.Pow(10, Constants.MoneyPrecision - Constants.MoneyDecimalPlaces);
        dbContext.Allocations.Add(Allocation.CreateInitial(ledger.Id, "EUR", [new FundAmount(FundOf(ledger).Id, tooLargeAmount)]));

        // Act & Assert
        await Should.ThrowAsync<DbUpdateException>(() => dbContext.SaveChangesAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Add_WhenIncomeAlreadyHasAnAllocation_ThrowsConflictException()
    {
        // Arrange
        var income = (await SeedIncomeAllocationAsync(GetContext())).Income.ShouldNotBeNull();
        var other = GetContext();
        var tracked = await other.AccountTransactions.Include(x => x.Account).SingleAsync(x => x.Id == income.Id);
        var fund = await other.Funds.Include(x => x.Budget).SingleAsync(x => x.Budget.LedgerId == tracked.Account.LedgerId);
        other.Allocations.Add(Allocation.CreateForIncome(tracked, [new AllocationStepDTO(fund.Id, 0, AllocationStepType.Remainder, null)], [fund]));

        // Act & Assert
        await Should.ThrowAsync<ConflictException>(() => other.SaveChangesAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Delete_WhenAllocationHasSteps_DeletesStepsAndRows()
    {
        // Arrange
        var allocation = await SeedAllocationAsync(GetContext());

        // Act
        var other = GetContext();
        other.Allocations.Remove(await other.Allocations.SingleAsync(x => x.Id == allocation.Id));
        await other.SaveChangesAsync(CancellationToken.None);

        // Assert
        await ShouldBeDeletedAsync(allocation.Id);
    }

    [Fact]
    public async Task Delete_WhenIncomeHasAnAllocation_DeletesTheAllocationWithItsStepsAndRows()
    {
        // Arrange
        var allocation = await SeedIncomeAllocationAsync(GetContext());

        // Act
        var other = GetContext();
        other.AccountTransactions.Remove(await other.AccountTransactions.SingleAsync(x => x.Id == allocation.IncomeId));
        await other.SaveChangesAsync(CancellationToken.None);

        // Assert
        await ShouldBeDeletedAsync(allocation.Id);
    }

    [Fact]
    public async Task SaveChanges_WhenTrackedAllocationIsUpdated_ReplacesStepsAndRows()
    {
        // Arrange
        var allocation = await SeedAllocationAsync(GetContext());
        var dbContext = GetContext();
        var tracked = await dbContext.Allocations.Include(x => x.Steps).Include(x => x.Transactions).SingleAsync(x => x.Id == allocation.Id);
        var fund = await dbContext.Funds.Include(x => x.Budget).SingleAsync(x => x.Budget.LedgerId == allocation.LedgerId);

        // Act
        tracked.Update(new Money(80, "EUR"), Date, null,
            [new AllocationStepDTO(fund.Id, 0, AllocationStepType.Percent, 25), new AllocationStepDTO(fund.Id, 1, AllocationStepType.Remainder, null)], [fund]);
        await dbContext.SaveChangesAsync(CancellationToken.None);

        // Assert
        var result = await GetContext().Allocations.Include(x => x.Steps).Include(x => x.Transactions).SingleAsync(x => x.Id == allocation.Id);
        result.Steps.OrderBy(x => x.Sequence).Select(x => x.Type).ShouldBe([AllocationStepType.Percent, AllocationStepType.Remainder]);
        result.Total.ShouldBe(80);
    }

    private async Task ShouldBeDeletedAsync(Guid allocationId)
    {
        var dbContext = GetContext();
        (await dbContext.Allocations.AnyAsync(x => x.Id == allocationId)).ShouldBeFalse();
        (await dbContext.AllocationSteps.AnyAsync(x => x.AllocationId == allocationId)).ShouldBeFalse();
        (await dbContext.FundTransactions.AnyAsync(x => x.AllocationId == allocationId)).ShouldBeFalse();
    }

    private static async Task<Allocation> SeedAllocationAsync(ApplicationDbContext dbContext)
    {
        var ledger = await SeedLedgerAsync(dbContext);
        var fund = FundOf(ledger);
        var allocation = Allocation.Create(ledger.Id, new Money(100, "EUR"), Date, null, [new AllocationStepDTO(fund.Id, 0, AllocationStepType.Remainder, null)], [fund]);
        dbContext.Allocations.Add(allocation);
        await dbContext.SaveChangesAsync(CancellationToken.None);
        return allocation;
    }

    private static async Task<Allocation> SeedIncomeAllocationAsync(ApplicationDbContext dbContext)
    {
        var ledger = await SeedLedgerAsync(dbContext);
        var fund = FundOf(ledger);
        var income = AccountTransaction.Create(AccountOf(ledger), new Money(100, "EUR"), Date, "Salary");
        var allocation = Allocation.CreateForIncome(income, [new AllocationStepDTO(fund.Id, 0, AllocationStepType.Remainder, null)], [fund]);
        dbContext.AddRange(income, allocation);
        await dbContext.SaveChangesAsync(CancellationToken.None);
        return allocation;
    }
}
