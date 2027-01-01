using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Enums;
using BudgetManager.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class ClosePositionTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    [Fact]
    public async Task ClosePosition_WhenGain_ShouldBookIncomeAllocatedToTheFund()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (budget, id) = await SeedBudgetWithPositionAsync();
        var cash = budget.Accounts.Single().Id;
        var food = FundId(budget, "Food");

        // Act
        await ClosePositionAsync(id, 130);

        // Assert
        var position = await GetPositionAsync(id);
        (position.IsClosed, position.LastValue, position.LastValueDate).ShouldBe((true, 130, PositionDate.AddDays(365)));
        var income = await DbContext.AccountTransactions.AsNoTracking().SingleAsync(x => x.Id == position.ResultId);
        (income.AccountId, income.Value, income.Title, income.Date, income.FundId)
            .ShouldBe((cash, new Money(30, "EUR"), "Bond", PositionDate.AddDays(365), null));
        var allocation = (await FindAllocationOfIncomeAsync(income.Id)).ShouldNotBeNull();
        allocation.Steps.ShouldHaveSingleItem().Type.ShouldBe(AllocationStepType.Remainder);
        (await FundBalanceAsync(budget.Id, food)).ShouldBe(230);
        (await UnallocatedAsync(budget.Id)).ShouldBe(0);
    }

    [Fact]
    public async Task ClosePosition_WhenLoss_ShouldBookExpensePaidFromTheFund()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (budget, id) = await SeedBudgetWithPositionAsync();
        var food = FundId(budget, "Food");

        // Act
        await ClosePositionAsync(id, 80);

        // Assert
        var position = await GetPositionAsync(id);
        var expense = await DbContext.AccountTransactions.AsNoTracking().SingleAsync(x => x.Id == position.ResultId);
        (expense.Value, expense.FundId).ShouldBe((new Money(-20, "EUR"), food));
        (await FundBalanceAsync(budget.Id, food)).ShouldBe(180);
    }

    [Fact]
    public async Task ClosePosition_WhenValueUnchanged_ShouldBookNothing()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (budget, id) = await SeedBudgetWithPositionAsync();

        // Act
        await ClosePositionAsync(id, 100);

        // Assert
        var position = await GetPositionAsync(id);
        (position.IsClosed, position.ResultId).ShouldBe((true, null));
        (await DbContext.AccountTransactions.CountAsync(x => x.Account.BudgetId == budget.Id && !x.IsInitial)).ShouldBe(0);
    }

    [Fact]
    public async Task ClosePosition_WhenAlreadyClosed_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (_, id) = await SeedBudgetWithPositionAsync();
        await ClosePositionAsync(id, 100);

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => ClosePositionAsync(id, 110));
        ex.Message.ShouldBe("Investment is already closed.");
    }

    [Fact]
    public async Task ClosePosition_WhenOfAnotherUser_ShouldThrowAuthorizationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (_, id) = await SeedBudgetWithPositionAsync();

        await MockAuthenticatedUserAsync();

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() => ClosePositionAsync(id, 130));
    }
}
