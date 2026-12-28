using BudgetManager.Application.Validators;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Persistence;

public class BudgetPersistenceTests(ITestOutputHelper testOutputHelper, PersistenceFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    [Fact]
    public async Task Delete_WhenBudgetHasAccounts_ShouldDeleteAccounts()
    {
        // Arrange
        var user = NewUser();
        var budget = Budget.Create(user.Id, "Budget", [("Cash", new(0, "EUR"))], []);
        await SaveAsync(user, budget);

        // Act
        var other = GetContext();
        other.Budgets.Remove(await other.Budgets.SingleAsync(x => x.Id == budget.Id));
        await other.SaveChangesAsync(CancellationToken.None);

        // Assert
        (await GetContext().Accounts.AnyAsync(x => x.BudgetId == budget.Id)).ShouldBeFalse();
    }

    [Fact]
    public async Task Delete_WhenBudgetHasFunds_ShouldDeleteFunds()
    {
        // Arrange
        var user = NewUser();
        var budget = Budget.Create(user.Id, "Budget", [], ["Food"]);
        await SaveAsync(user, budget);

        // Act
        var other = GetContext();
        other.Budgets.Remove(await other.Budgets.SingleAsync(x => x.Id == budget.Id));
        await other.SaveChangesAsync(CancellationToken.None);

        // Assert
        (await GetContext().Funds.AnyAsync(x => x.BudgetId == budget.Id)).ShouldBeFalse();
    }

    [Fact]
    public async Task Delete_WhenBudgetIsSuccessor_ShouldClearSuccessorIdOfPredecessor()
    {
        // Arrange
        var dbContext = GetContext();
        var budget = await SeedBudgetAsync(dbContext);
        var successor = budget.Close("Next", [("Food", null)], new Dictionary<Guid, Balance>());
        dbContext.Add(successor);
        await dbContext.SaveChangesAsync(CancellationToken.None);

        // Act
        var other = GetContext();
        other.Budgets.Remove(await other.Budgets.SingleAsync(x => x.Id == successor.Id));
        await other.SaveChangesAsync(CancellationToken.None);

        // Assert
        (await GetContext().Budgets.SingleAsync(x => x.Id == budget.Id)).SuccessorId.ShouldBeNull();
    }

    [Fact]
    public async Task Add_WhenBudgetAlreadyHasActiveFundWithTheSameName_ShouldThrowConflictException()
    {
        // Arrange
        var budget = await SeedBudgetAsync(GetContext());
        var other = GetContext();
        var budgetWithoutFundsLoaded = await other.Budgets.SingleAsync(x => x.Id == budget.Id);

        // Act & Assert
        other.Funds.Add(budgetWithoutFundsLoaded.AddFund("Food"));
        await Should.ThrowAsync<ConflictException>(() => other.SaveChangesAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Add_WhenBudgetHasArchivedFundWithTheSameName_ShouldSaveFund()
    {
        // Arrange
        var dbContext = GetContext();
        var budget = await SeedBudgetAsync(dbContext);
        budget.UpdateFund(FundOf(budget), "Food", isArchived: true);
        await dbContext.SaveChangesAsync(CancellationToken.None);

        // Act
        var fund = budget.AddFund("Food");
        dbContext.Funds.Add(fund);
        await dbContext.SaveChangesAsync(CancellationToken.None);

        // Assert
        (await GetContext().Funds.CountAsync(x => x.BudgetId == budget.Id && x.Name == "Food")).ShouldBe(2);
    }

    private async Task SaveAsync(User user, Budget budget)
    {
        var dbContext = GetContext();
        dbContext.AddRange(user, budget);
        await dbContext.SaveChangesAsync(CancellationToken.None);
    }
}
