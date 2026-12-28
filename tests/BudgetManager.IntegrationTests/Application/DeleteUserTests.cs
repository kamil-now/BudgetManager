using BudgetManager.Application.Commands;
using BudgetManager.Application.Queries;
using BudgetManager.Application.Validators;
using BudgetManager.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class DeleteUserTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private const string Password = "password";

    [Fact]
    public async Task DeleteUser_WhenPasswordIsCorrect_ShouldDeleteUser()
    {
        // Arrange
        var userId = await CreateUserAsync();

        // Act
        await Mediator.Send(new DeleteUserCommand(Password));

        // Assert
        (await DbContext.Users.AsNoTracking().AnyAsync(x => x.Id == userId)).ShouldBeFalse();
    }

    [Fact]
    public async Task DeleteUser_WhenUserHasSessions_ShouldDeleteThem()
    {
        // Arrange
        var email = $"test{Guid.NewGuid()}@email.com";
        var userId = await Mediator.Send(new CreateUserCommand(email, Password, "Test User"));
        MockCurrentUserService.MockUserId = userId.ToString();
        await Mediator.Send(new LoginCommand(email, Password));

        // Act
        await Mediator.Send(new DeleteUserCommand(Password));

        // Assert
        (await DbContext.Sessions.AsNoTracking().AnyAsync(x => x.UserId == userId)).ShouldBeFalse();
    }

    [Fact]
    public async Task DeleteUser_WhenUserOwnsData_ShouldDeleteEverything()
    {
        // Arrange
        await CreateUserAsync();
        var budgetId = await SeedDataAsync();

        // Act
        await Mediator.Send(new DeleteUserCommand(Password));

        // Assert
        (await CountRowsAsync(budgetId)).ShouldBe(new RowCounts());
    }

    [Fact]
    public async Task DeleteUser_WhenOtherUsersExist_ShouldKeepTheirData()
    {
        // Arrange
        await CreateUserAsync();
        var keptBudgetId = await SeedDataAsync();
        var keptRows = await CountRowsAsync(keptBudgetId);

        await CreateUserAsync();
        await SeedDataAsync();

        // Act
        await Mediator.Send(new DeleteUserCommand(Password));

        // Assert
        (await CountRowsAsync(keptBudgetId)).ShouldBe(keptRows);
    }

    [Fact]
    public async Task DeleteUser_WhenPasswordIsWrong_ShouldThrowValidationException()
    {
        // Arrange
        var userId = await CreateUserAsync();

        // Act & Assert
        var ex = await Should.ThrowAsync<ValidationException>(() => Mediator.Send(new DeleteUserCommand("wrong password")));
        ex.Message.ShouldBe("Password is incorrect.");
        (await DbContext.Users.AsNoTracking().AnyAsync(x => x.Id == userId)).ShouldBeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public async Task DeleteUser_WhenPasswordIsEmpty_ShouldThrowValidationException(string? password)
    {
        // Arrange
        var userId = await CreateUserAsync();

        // Act & Assert
        var ex = await Should.ThrowAsync<ValidationException>(() => Mediator.Send(new DeleteUserCommand(password!)));
        ex.Message.ShouldBe("Password cannot be empty.");
        (await DbContext.Users.AsNoTracking().AnyAsync(x => x.Id == userId)).ShouldBeTrue();
    }

    private sealed record RowCounts(
        int Budgets = 0,
        int Accounts = 0,
        int AccountTransactions = 0,
        int AccountTransfers = 0,
        int Funds = 0,
        int FundTransactions = 0,
        int Allocations = 0,
        int AllocationSteps = 0,
        int AllocationTemplates = 0,
        int AllocationTemplateSteps = 0);

    /// <summary>
    /// A budget of the current user with a row in every table that belongs to a budget; returns its id.
    /// </summary>
    private async Task<Guid> SeedDataAsync()
    {
        var budgetId = await Mediator.Send(new CreateBudgetCommand(
            "Budget",
            [new("Food")],
            [new(new(10, "EUR"), "Cash"), new(new(0, "EUR"), "Bank")],
            [new("Food", new(10, "EUR"))]));
        var budget = await Mediator.Send(new GetBudgetQuery(budgetId));
        var cash = budget.Accounts.Single(x => x.Name == "Cash").Id;
        var bank = budget.Accounts.Single(x => x.Name == "Bank").Id;
        var food = FundId(budget, "Food");
        await SeedIncomeAsync(cash, amounts: new FundAmount(food, 100));
        await SeedExpenseAsync(cash, food, 20);
        await SeedAllocationAsync(budgetId, "EUR", DateTimeOffset.UtcNow, new FundAmount(food, 5));
        await SeedTemplateAsync(budgetId, "Salary", StepsOf(new FundAmount(food, 100)));
        await Mediator.Send(new CreateAccountTransferCommand(cash, bank, new(10, "EUR"), DateTimeOffset.UtcNow, "Transfer"));
        return budgetId;
    }

    private async Task<RowCounts> CountRowsAsync(Guid budgetId) => new(
        await DbContext.Budgets.CountAsync(x => x.Id == budgetId),
        await DbContext.Accounts.CountAsync(x => x.BudgetId == budgetId),
        await DbContext.AccountTransactions.CountAsync(x => x.Account.BudgetId == budgetId),
        await DbContext.AccountTransfers.CountAsync(x => x.Expense.Account.BudgetId == budgetId),
        await DbContext.Funds.CountAsync(x => x.BudgetId == budgetId),
        await DbContext.FundTransactions.CountAsync(x => x.Allocation.BudgetId == budgetId),
        await DbContext.Allocations.CountAsync(x => x.BudgetId == budgetId),
        await DbContext.AllocationSteps.CountAsync(x => x.Allocation.BudgetId == budgetId),
        await DbContext.AllocationTemplates.CountAsync(x => x.BudgetId == budgetId),
        await DbContext.AllocationTemplateSteps.CountAsync(x => x.Fund.BudgetId == budgetId));

    private async Task<Guid> CreateUserAsync()
    {
        var userId = await Mediator.Send(new CreateUserCommand($"test{Guid.NewGuid()}@email.com", Password, "Test User"));
        MockCurrentUserService.MockUserId = userId.ToString();
        return userId;
    }
}
