using BudgetManager.Application.Commands;
using BudgetManager.Application.Models;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Enums;
using BudgetManager.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class CreateIncomeTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private static readonly DateTimeOffset Date = new(2026, 5, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task CreateIncome_WhenCalled_ShouldCreateTransactionWithoutFund()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");
        var accountId = budget.Accounts.Single().Id;

        // Act
        var id = await Mediator.Send(new CreateIncomeCommand(
            new(100, "EUR"), accountId, [new(FundId(budget, "Food"), 0, AllocationStepType.Remainder)], Date, "Salary"));

        // Assert
        var income = await DbContext.AccountTransactions.AsNoTracking().SingleAsync(x => x.Id == id);
        income.ShouldSatisfyAllConditions(
            x => x.AccountId.ShouldBe(accountId),
            x => x.FundId.ShouldBeNull(),
            x => x.Value.ShouldBe(new Money(100, "EUR")),
            x => x.Date.ShouldBe(Date),
            x => x.Title.ShouldBe("Salary"));
    }

    [Fact]
    public async Task CreateIncome_WhenCalled_ShouldCreateOneAllocationOfTheIncome()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food", "Rent");
        var food = FundId(budget, "Food");
        var rent = FundId(budget, "Rent");

        // Act
        var id = await Mediator.Send(new CreateIncomeCommand(
            new(300, "USD"),
            budget.Accounts.Single().Id,
            [new(food, 0, AllocationStepType.Fixed, 120), new(rent, 1, AllocationStepType.Percent, 50), new(rent, 2, AllocationStepType.Remainder)],
            Date,
            "Salary"));

        // Assert
        var allocation = await FindAllocationOfIncomeAsync(id);
        allocation.ShouldNotBeNull().ShouldSatisfyAllConditions(
            x => x.BudgetId.ShouldBe(budget.Id),
            x => x.Date.ShouldBe(Date),
            x => x.Currency.ShouldBe("USD"),
            x => x.Title.ShouldBeNull(),
            x => x.IsInitial.ShouldBeFalse(),
            x => x.Steps.Select(s => (s.FundId, s.Type, s.Value)).ShouldBe([
                (food, AllocationStepType.Fixed, 120m),
                (rent, AllocationStepType.Percent, 50m),
                (rent, AllocationStepType.Remainder, null)]),
            x => x.Transactions.Select(t => (t.FundId, t.Amount)).ShouldBe([(food, 120m), (rent, 90m), (rent, 90m)], ignoreOrder: true));
    }

    [Fact]
    public async Task CreateIncome_WhenAccountIsArchived_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");
        var accountId = await SeedAccountAsync(budget.Id, isArchived: true);
        var command = new CreateIncomeCommand(new(100, "EUR"), accountId, [new(FundId(budget, "Food"), 0, AllocationStepType.Remainder)], Date, "Salary");

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(command));
        ex.Message.ShouldBe("This operation is not allowed on an archived account.");
    }

    [Fact]
    public async Task CreateIncome_WhenFundIsArchived_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food", "Rent");
        var food = FundId(budget, "Food");
        await ArchiveFundAsync(budget, "Food");
        var command = new CreateIncomeCommand(new(100, "EUR"), budget.Accounts.Single().Id, [new(food, 0, AllocationStepType.Remainder)], Date, "Salary");

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(command));
        ex.Message.ShouldBe("This operation is not allowed on an archived fund.");
    }

    [Fact]
    public async Task CreateIncome_WhenStepsExceedIncome_ShouldThrowDomainExceptionAndCreateNothing()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");
        var accountId = budget.Accounts.Single().Id;
        var food = FundId(budget, "Food");
        var command = new CreateIncomeCommand(
            new(100, "EUR"), accountId, [new(food, 0, AllocationStepType.Fixed, 100.01m), new(food, 1, AllocationStepType.Remainder)], Date, "Salary");

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(command));
        ex.Message.ShouldBe("Amount 100 EUR is below the allocation's minimum of 100.01 EUR.");
        (await DbContext.AccountTransactions.AnyAsync(x => x.AccountId == accountId && !x.IsInitial)).ShouldBeFalse();
    }

    [Fact]
    public async Task CreateIncome_WhenStepsAreEmpty_ShouldCreateTransactionWithoutAllocation()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();

        // Act
        var id = await Mediator.Send(new CreateIncomeCommand(new(100, "EUR"), budget.Accounts.Single().Id, [], Date, "Salary"));

        // Assert
        (await DbContext.AccountTransactions.AsNoTracking().SingleAsync(x => x.Id == id)).Value.ShouldBe(new Money(100, "EUR"));
        (await FindAllocationOfIncomeAsync(id)).ShouldBeNull();
    }

    [Fact]
    public async Task CreateIncome_WhenValueIsNegative_ShouldThrowValidationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();
        var command = new CreateIncomeCommand(new(-100, "EUR"), budget.Accounts.Single().Id, [], Date, "Groceries");

        // Act & Assert
        var ex = await Should.ThrowAsync<ValidationException>(() => Mediator.Send(command));
        ex.Message.ShouldBe("Income amount must be greater than or equal zero.");
    }

    [Fact]
    public async Task CreateIncome_WhenFundBelongsToAnotherBudget_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");
        var otherBudget = await SeedBudgetAsync("Rent");
        var command = new CreateIncomeCommand(
            new(100, "EUR"), budget.Accounts.Single().Id, [new(FundId(otherBudget, "Rent"), 0, AllocationStepType.Remainder)], Date, "Salary");

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(command));
        ex.Message.ShouldBe("Allocated funds must belong to the budget.");
    }

    [Fact]
    public async Task CreateIncome_WhenFundBelongsToAnotherUser_ShouldThrowAuthorizationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var otherUsersBudget = await SeedBudgetAsync("Food");

        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();
        var command = new CreateIncomeCommand(
            new(100, "EUR"), budget.Accounts.Single().Id, [new(FundId(otherUsersBudget, "Food"), 0, AllocationStepType.Remainder)], Date, "Salary");

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() => Mediator.Send(command));
    }

    [Fact]
    public async Task CreateIncome_WhenPositionIsClosed_And_InAnotherAccount_ShouldLinkIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (budget, positionId) = await SeedBudgetWithPositionAsync();
        var bank = await SeedAccountAsync(budget.Id);
        await ClosePositionAsync(positionId, 100);

        // Act
        var id = await Mediator.Send(new CreateIncomeCommand(new(5, "EUR"), bank, [], PositionDate.AddDays(400), "Dividend", positionId));

        // Assert
        (await GetTransactionAsync(id)).PositionId.ShouldBe(positionId);
    }

    [Theory]
    [InlineData("USD", 0, "A payout must be in the currency of its investment, EUR.")]
    [InlineData("EUR", -1, "Payout date cannot be before the opening date of the investment.")]
    public async Task CreateIncome_WhenItDoesNotFitThePosition_ShouldThrowDomainException(string currency, int days, string message)
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (budget, positionId) = await SeedBudgetWithPositionAsync();

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(new CreateIncomeCommand(
            new(5, currency), budget.Accounts.Single().Id, [], PositionDate.AddDays(days), null, positionId)));
        ex.Message.ShouldBe(message);
    }

    [Fact]
    public async Task CreateIncome_WhenPositionOfAnotherBudget_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (_, positionId) = await SeedBudgetWithPositionAsync();
        var budget = await SeedBudgetAsync("Food");

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => SeedPayoutAsync(budget.Accounts.Single().Id, positionId));
        ex.Message.ShouldBe("Investment must belong to the account's budget.");
    }

    [Fact]
    public async Task CreateIncome_WhenPositionOfAnotherUser_ShouldThrowAuthorizationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (_, positionId) = await SeedBudgetWithPositionAsync();
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() => SeedPayoutAsync(budget.Accounts.Single().Id, positionId));
    }
}
