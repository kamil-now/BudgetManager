using BudgetManager.Application.Models;
using BudgetManager.Application.Queries;
using BudgetManager.Application.Validators;
using BudgetManager.Domain.Enums;
using BudgetManager.Domain.Models;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class GetAccountTransactionTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private static readonly DateTimeOffset Date = new(2026, 5, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task GetAccountTransaction_WhenTransactionIsExpense_ShouldReturnItWithTheFund()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");
        var accountId = budget.Accounts.Single().Id;
        var food = FundId(budget, "Food");
        var id = await SeedExpenseAsync(accountId, food, 30, Date);

        // Act
        var result = await Mediator.Send(new GetAccountTransactionQuery(accountId, id));

        // Assert
        result.ShouldSatisfyAllConditions(
            x => x.Id.ShouldBe(id),
            x => x.AccountId.ShouldBe(accountId),
            x => x.Value.ShouldBe(new Money(-30, "EUR")),
            x => x.Date.ShouldBe(Date),
            x => x.Title.ShouldBe("Expense"),
            x => x.FundId.ShouldBe(food),
            x => x.Steps.ShouldBeEmpty());
    }

    [Fact]
    public async Task GetAccountTransaction_WhenTransactionIsIncome_ShouldReturnItsAllocationStepsInOrder()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food", "Rent");
        var accountId = budget.Accounts.Single().Id;
        var food = FundId(budget, "Food");
        var rent = FundId(budget, "Rent");
        var id = await SeedIncomeAsync(accountId, Date, new FundAmount(rent, 60), new FundAmount(food, 40));

        // Act
        var result = await Mediator.Send(new GetAccountTransactionQuery(accountId, id));

        // Assert
        result.ShouldSatisfyAllConditions(
            x => x.Value.ShouldBe(new Money(100, "EUR")),
            x => x.FundId.ShouldBeNull(),
            x => x.Steps.ShouldBe([
                new AllocationStepDTO(rent, 0, AllocationStepType.Fixed, 60),
                new AllocationStepDTO(food, 1, AllocationStepType.Remainder)]));
    }

    [Fact]
    public async Task GetAccountTransaction_WhenTransactionBelongsToAnotherUser_ShouldThrowAuthorizationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");
        var accountId = budget.Accounts.Single().Id;
        var id = await SeedExpenseAsync(accountId, FundId(budget, "Food"), 30);

        await MockAuthenticatedUserAsync();

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() => Mediator.Send(new GetAccountTransactionQuery(accountId, id)));
    }

    [Fact]
    public async Task GetAccountTransaction_WhenIncomeIsLinkedToAPosition_ShouldReturnThePosition()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (budget, positionId) = await SeedBudgetWithPositionAsync();
        var cash = budget.Accounts.Single().Id;
        var id = await SeedPayoutAsync(cash, positionId);

        // Act
        var result = await Mediator.Send(new GetAccountTransactionQuery(cash, id));

        // Assert
        result.PositionId.ShouldBe(positionId);
    }
}
