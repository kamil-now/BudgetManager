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
        var ledgerId = await SeedDataAsync();

        // Act
        await Mediator.Send(new DeleteUserCommand(Password));

        // Assert
        (await CountRowsAsync(ledgerId)).ShouldBe(new RowCounts());
    }

    [Fact]
    public async Task DeleteUser_WhenOtherUsersExist_ShouldKeepTheirData()
    {
        // Arrange
        await CreateUserAsync();
        var keptLedgerId = await SeedDataAsync();
        var keptRows = await CountRowsAsync(keptLedgerId);

        await CreateUserAsync();
        await SeedDataAsync();

        // Act
        await Mediator.Send(new DeleteUserCommand(Password));

        // Assert
        (await CountRowsAsync(keptLedgerId)).ShouldBe(keptRows);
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
        int Ledgers = 0,
        int Accounts = 0,
        int AccountTransactions = 0,
        int AccountTransfers = 0,
        int Budgets = 0,
        int Funds = 0,
        int FundTransactions = 0,
        int Allocations = 0,
        int AllocationSteps = 0,
        int AllocationTemplates = 0,
        int AllocationTemplateSteps = 0);

    /// <summary>
    /// A ledger of the current user with a row in every table that belongs to a ledger; returns its id.
    /// </summary>
    private async Task<Guid> SeedDataAsync()
    {
        var ledgerId = await Mediator.Send(new CreateLedgerCommand(
            "Ledger",
            [new("Budget", [new("Food")])],
            [new(new(10, "EUR"), "Cash"), new(new(0, "EUR"), "Bank")],
            [new("Budget", "Food", new(10, "EUR"))]));
        var ledger = await Mediator.Send(new GetLedgerQuery(ledgerId));
        var cash = ledger.Accounts.Single(x => x.Name == "Cash").Id;
        var bank = ledger.Accounts.Single(x => x.Name == "Bank").Id;
        var food = FundId(ledger, "Food");
        await SeedIncomeAsync(cash, amounts: new FundAmount(food, 100));
        await SeedExpenseAsync(cash, food, 20);
        await SeedAllocationAsync(ledgerId, "EUR", DateTimeOffset.UtcNow, new FundAmount(food, 5));
        await SeedTemplateAsync(ledgerId, "Salary", StepsOf(new FundAmount(food, 100)));
        await Mediator.Send(new CreateAccountTransferCommand(cash, bank, new(10, "EUR"), DateTimeOffset.UtcNow, "Transfer"));
        return ledgerId;
    }

    private async Task<RowCounts> CountRowsAsync(Guid ledgerId) => new(
        await DbContext.Ledgers.CountAsync(x => x.Id == ledgerId),
        await DbContext.Accounts.CountAsync(x => x.LedgerId == ledgerId),
        await DbContext.AccountTransactions.CountAsync(x => x.Account.LedgerId == ledgerId),
        await DbContext.AccountTransfers.CountAsync(x => x.Expense.Account.LedgerId == ledgerId),
        await DbContext.Budgets.CountAsync(x => x.LedgerId == ledgerId),
        await DbContext.Funds.CountAsync(x => x.Budget.LedgerId == ledgerId),
        await DbContext.FundTransactions.CountAsync(x => x.Allocation.LedgerId == ledgerId),
        await DbContext.Allocations.CountAsync(x => x.LedgerId == ledgerId),
        await DbContext.AllocationSteps.CountAsync(x => x.Allocation.LedgerId == ledgerId),
        await DbContext.AllocationTemplates.CountAsync(x => x.LedgerId == ledgerId),
        await DbContext.AllocationTemplateSteps.CountAsync(x => x.Fund.Budget.LedgerId == ledgerId));

    private async Task<Guid> CreateUserAsync()
    {
        var userId = await Mediator.Send(new CreateUserCommand($"test{Guid.NewGuid()}@email.com", Password, "Test User"));
        MockCurrentUserService.MockUserId = userId.ToString();
        return userId;
    }
}
