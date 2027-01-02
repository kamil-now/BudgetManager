using BudgetManager.Application.Commands;
using BudgetManager.Application.Queries;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class CreateAccountTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    [Fact]
    public async Task CreateAccount_WhenBudgetBelongsToAnotherUser_ShouldThrowAuthorizationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();

        await MockAuthenticatedUserAsync();
        var command = new CreateAccountCommand(budget.Id, new(0, "PLN"), "Test Account");

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() => Mediator.Send(command));
    }

    [Fact]
    public async Task CreateAccount_WhenBudgetHasAccounts_ShouldListItFirst()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();

        // Act
        await Mediator.Send(new CreateAccountCommand(budget.Id, new(0, "EUR"), "Zeta"));

        // Assert
        (await Mediator.Send(new GetBudgetQuery(budget.Id))).Accounts.Select(x => x.Name).ShouldBe(["Zeta", "Cash"]);
    }

    [Fact]
    public async Task CreateAccount_WhenInitialBalanceHasTooManyDecimalPlaces_ShouldThrowValidationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();

        var command = new CreateAccountCommand(budget.Id, new(123.456m, "PLN"), "Test Account");

        // Act & Assert
        var ex = await Should.ThrowAsync<ValidationException>(() => Mediator.Send(command));
        ex.Message.ShouldBe($"InitialBalance amount value '123.456' cannot have more than {Constants.MoneyDecimalPlaces} decimal places.");
    }

    [Fact]
    public async Task CreateAccount_WhenCalled_ShouldCreateItWithItsInitialBalance()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();

        var command = new CreateAccountCommand(budget.Id, new(123, "PLN"), "Test Account");

        // Act
        var accountId = await Mediator.Send(command);

        // Assert
        var account = await DbContext.Accounts.AsNoTracking().Include(x => x.Transactions).SingleAsync(x => x.Id == accountId);
        account.ShouldSatisfyAllConditions(
            x => x.Name.ShouldBe(command.Name),
            x => x.BudgetId.ShouldBe(budget.Id),
            x => x.Transactions.ShouldHaveSingleItem().Value.ShouldBe(command.InitialBalance));
    }

    [Fact]
    public async Task CreateAccount_WhenMarkedAsInvestment_ShouldStoreTheMark()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();

        // Act
        var id = await Mediator.Send(new CreateAccountCommand(budget.Id, new(0, "EUR"), "Broker", IsInvestmentAccount: true));

        // Assert
        (await Mediator.Send(new GetAccountQuery(id))).IsInvestmentAccount.ShouldBeTrue();
    }
}
