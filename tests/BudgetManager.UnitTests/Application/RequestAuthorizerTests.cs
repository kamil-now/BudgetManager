using System.Linq.Expressions;
using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Security;
using BudgetManager.Application.Services;
using BudgetManager.Application.Validators;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Interfaces;
using NSubstitute;
using Shouldly;

namespace BudgetManager.UnitTests.Application;

public class RequestAuthorizerTests
{
    private record UndeclaredRequest;

    private record AnonymousRequest : IAnonymousRequest;

    private record NoResourceRequest : IRequiresAccess
    {
        IEnumerable<Resource> IRequiresAccess.Resources => [];
    }

    private record BlockDemoUserRequest : IRequiresAccess, IBlockDemoUser
    {
        IEnumerable<Resource> IRequiresAccess.Resources => [];
    }

    private record DemoUserRequest(Guid UserId) : IRequiresAccess
    {
        IEnumerable<Resource> IRequiresAccess.Resources => [Resource.DemoUser(UserId)];
    }

    private record AccountRequest(params Guid[] AccountIds) : IRequiresAccess
    {
        IEnumerable<Resource> IRequiresAccess.Resources => [.. AccountIds.Select(Resource.Of<Account>)];
    }

    [Fact]
    public async Task AuthorizeAsync_WhenRequestDeclaresNothing_ShouldRequireAuthentication()
    {
        // Arrange
        var authorizer = CreateAuthorizer(null, out _);

        // Act & Assert
        await Should.ThrowAsync<AuthenticationException>(() => authorizer.AuthorizeAsync(new UndeclaredRequest(), default));
    }

    [Fact]
    public async Task AuthorizeAsync_WhenRequestDeclaresNothing_And_UserIsSignedIn_ShouldThrowInvalidOperationException()
    {
        // Arrange
        var authorizer = CreateAuthorizer(Guid.NewGuid(), out _);

        // Act & Assert
        await Should.ThrowAsync<InvalidOperationException>(() => authorizer.AuthorizeAsync(new UndeclaredRequest(), default));
    }

    [Fact]
    public async Task AuthorizeAsync_WhenRequestIsAnonymous_ShouldNotRequireAUser()
    {
        // Arrange
        var authorizer = CreateAuthorizer(null, out _);

        // Act & Assert
        await Should.NotThrowAsync(() => authorizer.AuthorizeAsync(new AnonymousRequest(), default));
    }

    [Fact]
    public async Task AuthorizeAsync_WhenResourceIsOwnedByAnotherUser_ShouldThrowAuthorizationException()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var accountId = Guid.NewGuid();
        var authorizer = CreateAuthorizer(userId, out var repository);
        repository.TryGetOwnerIdAsync(accountId, Arg.Any<Expression<Func<Account, Guid>>>(), Arg.Any<CancellationToken>()).Returns(Guid.NewGuid());

        // Act & Assert
        var ex = await Should.ThrowAsync<AuthorizationException>(() => authorizer.AuthorizeAsync(new AccountRequest(accountId), default));
        ex.Message.ShouldBeEquivalentTo($"Account with ID '{accountId}' cannot be accessed by user with ID '{userId}'.");
    }

    [Fact]
    public async Task AuthorizeAsync_WhenResourceDoesNotExist_ShouldThrowAuthorizationException()
    {
        // Arrange
        var accountId = Guid.NewGuid();
        var authorizer = CreateAuthorizer(Guid.NewGuid(), out var repository);
        repository.TryGetOwnerIdAsync(accountId, Arg.Any<Expression<Func<Account, Guid>>>(), Arg.Any<CancellationToken>()).Returns((Guid?)null);

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() => authorizer.AuthorizeAsync(new AccountRequest(accountId), default));
    }

    [Fact]
    public async Task AuthorizeAsync_WhenOneOfTheResourcesIsOwnedByAnotherUser_ShouldThrowAuthorizationException()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var ownAccountId = Guid.NewGuid();
        var otherAccountId = Guid.NewGuid();
        var authorizer = CreateAuthorizer(userId, out var repository);
        repository.TryGetOwnerIdAsync(ownAccountId, Arg.Any<Expression<Func<Account, Guid>>>(), Arg.Any<CancellationToken>()).Returns(userId);
        repository.TryGetOwnerIdAsync(otherAccountId, Arg.Any<Expression<Func<Account, Guid>>>(), Arg.Any<CancellationToken>()).Returns(Guid.NewGuid());

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() => authorizer.AuthorizeAsync(new AccountRequest(ownAccountId, otherAccountId), default));
    }

    [Fact]
    public async Task AuthorizeAsync_WhenAllResourcesAreOwnedByTheUser_ShouldCheckEveryResource()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var accountId = Guid.NewGuid();
        var targetAccountId = Guid.NewGuid();
        var authorizer = CreateAuthorizer(userId, out var repository);
        repository.TryGetOwnerIdAsync(Arg.Any<Guid>(), Arg.Any<Expression<Func<Account, Guid>>>(), Arg.Any<CancellationToken>()).Returns(userId);

        // Act
        await authorizer.AuthorizeAsync(new AccountRequest(accountId, targetAccountId), default);

        // Assert
        await repository.Received(1).TryGetOwnerIdAsync(accountId, Arg.Any<Expression<Func<Account, Guid>>>(), Arg.Any<CancellationToken>());
        await repository.Received(1).TryGetOwnerIdAsync(targetAccountId, Arg.Any<Expression<Func<Account, Guid>>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AuthorizeAsync_WhenUserNoLongerExists_ShouldThrowAuthenticationException()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var authorizer = CreateAuthorizer(userId, out var repository);
        repository.TryGetOwnerIdAsync(userId, Arg.Any<Expression<Func<User, Guid>>>(), Arg.Any<CancellationToken>()).Returns((Guid?)null);

        // Act & Assert
        var ex = await Should.ThrowAsync<AuthenticationException>(() => authorizer.AuthorizeAsync(new NoResourceRequest(), default));
        ex.Message.ShouldBe($"User with ID '{userId}' no longer exists.");
    }

    [Fact]
    public async Task AuthorizeAsync_WhenRequestDeclaresNoResources_ShouldCheckTheUserExists()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var authorizer = CreateAuthorizer(userId, out var repository);

        // Act
        await authorizer.AuthorizeAsync(new NoResourceRequest(), default);

        // Assert
        await repository.Received(1).TryGetOwnerIdAsync(userId, Arg.Any<Expression<Func<User, Guid>>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AuthorizeAsync_WhenDemoUserSendsBlockDemoUserRequest_ShouldThrowAuthorizationException()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var authorizer = CreateAuthorizer(userId, out var repository);
        repository.TryGetDemoIdAsync(userId, Arg.Any<CancellationToken>()).Returns(Guid.NewGuid());

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() => authorizer.AuthorizeAsync(new BlockDemoUserRequest(), default));
    }

    [Fact]
    public async Task AuthorizeAsync_WhenRealUserSendsBlockDemoUserRequest_ShouldNotThrow()
    {
        // Arrange
        var authorizer = CreateAuthorizer(Guid.NewGuid(), out _);

        // Act & Assert
        await Should.NotThrowAsync(() => authorizer.AuthorizeAsync(new BlockDemoUserRequest(), default));
    }

    [Fact]
    public async Task AuthorizeAsync_WhenResourceIsUserOfAnotherDemo_ShouldThrowAuthorizationException()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var otherId = Guid.NewGuid();
        var authorizer = CreateAuthorizer(userId, out var repository);
        repository.TryGetDemoIdAsync(userId, Arg.Any<CancellationToken>()).Returns(Guid.NewGuid());
        repository.TryGetDemoIdAsync(otherId, Arg.Any<CancellationToken>()).Returns(Guid.NewGuid());

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() => authorizer.AuthorizeAsync(new DemoUserRequest(otherId), default));
    }

    [Fact]
    public async Task AuthorizeAsync_WhenResourceIsUserOfTheCallersDemo_ShouldNotThrow()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var otherId = Guid.NewGuid();
        var demoId = Guid.NewGuid();
        var authorizer = CreateAuthorizer(userId, out var repository);
        repository.TryGetDemoIdAsync(userId, Arg.Any<CancellationToken>()).Returns(demoId);
        repository.TryGetDemoIdAsync(otherId, Arg.Any<CancellationToken>()).Returns(demoId);

        // Act & Assert
        await Should.NotThrowAsync(() => authorizer.AuthorizeAsync(new DemoUserRequest(otherId), default));
    }

    [Fact]
    public async Task AuthorizeAsync_WhenCallerAndResourceUserAreBothReal_ShouldThrowAuthorizationException()
    {
        // Arrange
        var authorizer = CreateAuthorizer(Guid.NewGuid(), out _);

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() => authorizer.AuthorizeAsync(new DemoUserRequest(Guid.NewGuid()), default));
    }

    private static RequestAuthorizer CreateAuthorizer(Guid? userId, out IRepository repository)
    {
        var currentUser = Substitute.For<ICurrentUserService>();
        if (userId is Guid id)
        {
            currentUser.UserId.Returns(id);
        }
        else
        {
            currentUser.UserId.Returns(_ => throw new AuthenticationException("User ID is invalid."));
        }

        repository = Substitute.For<IRepository>();
        if (userId is Guid existingUserId)
        {
            repository.TryGetOwnerIdAsync(existingUserId, Arg.Any<Expression<Func<User, Guid>>>(), Arg.Any<CancellationToken>()).Returns(existingUserId);
        }

        return new RequestAuthorizer(currentUser, repository);
    }
}
