using BudgetManager.Application.Commands;
using BudgetManager.Application.Queries;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class MoveAccountTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    [Theory]
    [InlineData(0, new[] { "Cash", "Savings", "Bank" })]
    [InlineData(1, new[] { "Savings", "Cash", "Bank" })]
    [InlineData(2, new[] { "Savings", "Bank", "Cash" })]
    public async Task MoveAccount_WhenValid_ShouldListTheAccountAtTheSequence(int sequence, string[] expected)
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();
        await Mediator.Send(new CreateAccountCommand(budget.Id, new(0, "EUR"), "Bank"));
        await Mediator.Send(new CreateAccountCommand(budget.Id, new(0, "EUR"), "Savings"));

        // Act
        await Mediator.Send(new MoveAccountCommand(budget.Accounts.Single().Id, sequence));

        // Assert
        (await Mediator.Send(new GetBudgetQuery(budget.Id))).Accounts.Select(x => x.Name).ShouldBe(expected);
    }

    [Fact]
    public async Task MoveAccount_WhenBudgetHasArchivedAccounts_ShouldKeepArchivedAccountsLast()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();
        await Mediator.Send(new CreateAccountCommand(budget.Id, new(0, "EUR"), "Bank"));
        var savings = await Mediator.Send(new CreateAccountCommand(budget.Id, new(0, "EUR"), "Savings"));
        await Mediator.Send(new UpdateAccountCommand(savings, "Savings", IsArchived: true));

        // Act
        await Mediator.Send(new MoveAccountCommand(budget.Accounts.Single().Id, 0));

        // Assert
        (await Mediator.Send(new GetBudgetQuery(budget.Id))).Accounts.Select(x => x.Name).ShouldBe(["Cash", "Bank", "Savings"]);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    public async Task MoveAccount_WhenSequenceIsOutOfRange_ShouldThrowDomainException(int sequence)
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();
        await Mediator.Send(new CreateAccountCommand(budget.Id, new(0, "EUR"), "Bank"));
        var savings = await Mediator.Send(new CreateAccountCommand(budget.Id, new(0, "EUR"), "Savings"));
        await Mediator.Send(new UpdateAccountCommand(savings, "Savings", IsArchived: true));

        // Act & Assert
        await Should.ThrowAsync<DomainException>(() => Mediator.Send(new MoveAccountCommand(budget.Accounts.Single().Id, sequence)));
    }

    [Fact]
    public async Task MoveAccount_WhenAccountIsArchived_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();
        var bank = await Mediator.Send(new CreateAccountCommand(budget.Id, new(0, "EUR"), "Bank"));
        await Mediator.Send(new UpdateAccountCommand(bank, "Bank", IsArchived: true));

        // Act & Assert
        await Should.ThrowAsync<DomainException>(() => Mediator.Send(new MoveAccountCommand(bank, 0)));
    }

    [Fact]
    public async Task MoveAccount_WhenAccountBelongsToAnotherUser_ShouldThrowAuthorizationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();

        await MockAuthenticatedUserAsync();

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() => Mediator.Send(new MoveAccountCommand(budget.Accounts.Single().Id, 0)));
    }
}
