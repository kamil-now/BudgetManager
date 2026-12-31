using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class CreatePositionTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    [Fact]
    public async Task CreatePosition_WhenValid_ShouldStoreAnOpenPositionWithoutBookingAnything()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");
        var cash = budget.Accounts.Single().Id;
        var food = FundId(budget, "Food");

        // Act
        var id = await SeedPositionAsync(cash, food, 100, "Bond");

        // Assert
        var position = await GetPositionAsync(id);
        (position.AccountId, position.FundId, position.Name, position.OpenedOn, position.OpeningValue)
            .ShouldBe((cash, food, "Bond", PositionDate, new Money(100, "EUR")));
        (position.LastValue, position.LastValueDate, position.IsClosed).ShouldBe((null, null, false));
        (await DbContext.AccountTransactions.CountAsync(x => x.AccountId == cash && !x.IsInitial)).ShouldBe(0);
    }

    [Theory]
    [InlineData("", 100, "Investment name cannot be empty.")]
    [InlineData("Bond", 100.001, "Opening value amount value '100.001' cannot have more than 2 decimal places.")]
    public async Task CreatePosition_WhenInputIsInvalid_ShouldThrowValidationException(string name, decimal value, string message)
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");

        // Act & Assert
        var ex = await Should.ThrowAsync<ValidationException>(() => SeedPositionAsync(budget.Accounts.Single().Id, FundId(budget, "Food"), value, name));
        ex.Message.ShouldBe(message);
    }

    [Fact]
    public async Task CreatePosition_WhenFundIsArchived_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");
        await ArchiveFundAsync(budget, "Food");

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => SeedPositionAsync(budget.Accounts.Single().Id, FundId(budget, "Food")));
        ex.Message.ShouldBe("This operation is not allowed on an archived fund.");
    }

    [Fact]
    public async Task CreatePosition_WhenFundOfAnotherUser_ShouldThrowAuthorizationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var other = await SeedBudgetAsync("Food");

        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() => SeedPositionAsync(budget.Accounts.Single().Id, FundId(other, "Food")));
    }
}
