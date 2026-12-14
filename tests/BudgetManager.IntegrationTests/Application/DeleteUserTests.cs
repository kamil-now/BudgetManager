using BudgetManager.Application.Commands;
using BudgetManager.Application.Validators;
using BudgetManager.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class DeleteUserTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private const string Password = "password";

    private ApplicationDbContext DbContext => _fixture.GetService<ApplicationDbContext>(_testOutputHelper)
        ?? throw new InvalidOperationException($"{nameof(ApplicationDbContext)} is not registered in the service collection.");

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
        var user = await Mediator.Send(new CreateUserCommand(email, Password, "Test User"));
        MockCurrentUserService.MockUserId = user.Id.ToString();
        await Mediator.Send(new LoginCommand(email, Password));

        // Act
        await Mediator.Send(new DeleteUserCommand(Password));

        // Assert
        (await DbContext.Sessions.AsNoTracking().AnyAsync(x => x.UserId == user.Id)).ShouldBeFalse();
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
        var user = await Mediator.Send(new CreateUserCommand($"test{Guid.NewGuid()}@email.com", Password, "Test User"));
        MockCurrentUserService.MockUserId = user.Id.ToString();
        return user.Id;
    }
}
