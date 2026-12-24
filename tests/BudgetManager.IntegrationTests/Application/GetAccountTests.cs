using BudgetManager.Application.Commands;
using BudgetManager.Application.Queries;
using BudgetManager.Application.Validators;
using BudgetManager.Domain.Models;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class GetAccountTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    [Fact]
    public async Task GetAccount_WhenAccountBelongsToUser_ShouldReturnAccountWithBalance()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();
        var accountId = await Mediator.Send(new CreateAccountCommand(ledger.Id, new(150, "PLN"), "Savings"));

        // Act
        var result = await Mediator.Send(new GetAccountQuery(accountId));

        // Assert
        result.ShouldSatisfyAllConditions(
            x => x.Id.ShouldBe(accountId),
            x => x.Name.ShouldBe("Savings"),
            x => x.IsArchived.ShouldBeFalse(),
            x => x.Balance.ShouldBe(new Balance([new Money(150, "PLN")])));
    }

    [Fact]
    public async Task GetAccount_WhenAccountHasTransactionsInSeveralCurrencies_ShouldReturnSummedBalance()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        var food = FundId(ledger, "Food");
        var accountId = await Mediator.Send(new CreateAccountCommand(ledger.Id, new(10, "PLN"), "Savings"));
        await SeedIncomeAsync(accountId, amounts: new FundAmount(food, 150));
        await SeedExpenseAsync(accountId, food, 20);

        // Act
        var result = await Mediator.Send(new GetAccountQuery(accountId));

        // Assert
        result.Balance.ShouldBe(new Balance([new Money(130, "EUR"), new Money(10, "PLN")]), ignoreOrder: true);
    }

    [Fact]
    public async Task GetAccount_WhenAccountBelongsToAnotherUser_ShouldThrowAuthorizationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();

        await MockAuthenticatedUserAsync();

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() => Mediator.Send(new GetAccountQuery(ledger.Accounts.Single().Id)));
    }
}
