using BudgetManager.Application.Models;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Enums;
using BudgetManager.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Persistence;

public class FundPersistenceTests(ITestOutputHelper testOutputHelper, PersistenceFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    [Fact]
    public async Task Delete_WhenFundHasAllocationTemplateSteps_DeletesSteps()
    {
        // Arrange
        var dbContext = GetContext();
        var budget = await SeedBudgetAsync(dbContext);
        var fund = FundOf(budget);
        var template = budget.AddAllocationTemplate("Salary", [new AllocationStepDTO(fund.Id, 0, AllocationStepType.Remainder, null)], [fund]);
        dbContext.AllocationTemplates.Add(template);
        await dbContext.SaveChangesAsync(CancellationToken.None);

        // Act
        var other = GetContext();
        other.Funds.Remove(await other.Funds.SingleAsync(x => x.Id == fund.Id));
        await other.SaveChangesAsync(CancellationToken.None);

        // Assert
        var result = await GetContext().AllocationTemplates.Include(x => x.Steps).SingleAsync(x => x.Id == template.Id);
        result.Steps.ShouldBeEmpty();
    }

    [Fact]
    public async Task Delete_WhenFundHasAllocationSteps_DeletesStepsAndRows()
    {
        // Arrange
        var dbContext = GetContext();
        var budget = await SeedBudgetAsync(dbContext);
        var fund = FundOf(budget);
        var allocation = Allocation.Create(budget.Id, new Money(10, "EUR"), Date, null, [new AllocationStepDTO(fund.Id, 0, AllocationStepType.Remainder, null)], [fund]);
        dbContext.Allocations.Add(allocation);
        await dbContext.SaveChangesAsync(CancellationToken.None);

        // Act
        var other = GetContext();
        other.Funds.Remove(await other.Funds.SingleAsync(x => x.Id == fund.Id));
        await other.SaveChangesAsync(CancellationToken.None);

        // Assert
        var result = await GetContext().Allocations.Include(x => x.Steps).Include(x => x.Transactions).SingleAsync(x => x.Id == allocation.Id);
        result.Steps.ShouldBeEmpty();
        result.Transactions.ShouldBeEmpty();
    }

    [Fact]
    public async Task Delete_WhenFundPaidAnExpense_KeepsTheExpenseWithoutFund()
    {
        // Arrange
        var dbContext = GetContext();
        var budget = await SeedBudgetAsync(dbContext);
        var fund = FundOf(budget);
        var expense = AccountTransaction.Create(AccountOf(budget), new Money(-20, "EUR"), Date, "Groceries", fund);
        dbContext.AccountTransactions.Add(expense);
        await dbContext.SaveChangesAsync(CancellationToken.None);

        // Act
        var other = GetContext();
        other.Funds.Remove(await other.Funds.SingleAsync(x => x.Id == fund.Id));
        await other.SaveChangesAsync(CancellationToken.None);

        // Assert
        (await GetContext().AccountTransactions.SingleAsync(x => x.Id == expense.Id)).FundId.ShouldBeNull();
    }
}
