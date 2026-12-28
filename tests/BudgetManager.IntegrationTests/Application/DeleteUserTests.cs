using BudgetManager.Application.Commands;
using BudgetManager.Application.Validators;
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
    public async Task DeleteUser_WhenUserHasClosedBudget_ShouldDeleteItWithItsSuccessor()
    {
        // Arrange
        var userId = await CreateUserAsync();
        var (closed, successor) = await SeedClosedBudgetAsync();

        // Act
        await Mediator.Send(new DeleteUserCommand(Password));

        // Assert
        (await DbContext.Budgets.AsNoTracking().CountAsync(x => x.Id == closed || x.Id == successor || x.OwnerId == userId)).ShouldBe(0);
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

    private async Task<Guid> CreateUserAsync()
    {
        var userId = await Mediator.Send(new CreateUserCommand($"test{Guid.NewGuid()}@email.com", Password, "Test User"));
        MockCurrentUserService.MockUserId = userId.ToString();
        return userId;
    }
}
