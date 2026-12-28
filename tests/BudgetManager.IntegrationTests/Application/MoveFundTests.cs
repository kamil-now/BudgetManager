using BudgetManager.Application.Commands;
using BudgetManager.Application.Queries;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class MoveFundTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    [Theory]
    [InlineData(0, new[] { "Food", "Rent", "Bills" })]
    [InlineData(1, new[] { "Rent", "Food", "Bills" })]
    [InlineData(2, new[] { "Rent", "Bills", "Food" })]
    public async Task MoveFund_WhenValid_ShouldListTheFundAtTheSequence(int sequence, string[] expected)
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food", "Rent", "Bills");

        // Act
        await Mediator.Send(new MoveFundCommand(FundId(budget, "Food"), sequence));

        // Assert
        (await Mediator.Send(new GetBudgetQuery(budget.Id))).Funds.Select(x => x.Name).ShouldBe(expected);
    }

    [Fact]
    public async Task MoveFund_WhenBudgetHasArchivedFunds_ShouldKeepArchivedFundsLast()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food", "Rent", "Old");
        await ArchiveFundAsync(budget, "Old");

        // Act
        await Mediator.Send(new MoveFundCommand(FundId(budget, "Food"), 1));

        // Assert
        (await Mediator.Send(new GetBudgetQuery(budget.Id))).Funds.Select(x => x.Name).ShouldBe(["Rent", "Food", "Old"]);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    public async Task MoveFund_WhenSequenceIsOutOfRange_ShouldThrowDomainException(int sequence)
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food", "Rent", "Old");
        await ArchiveFundAsync(budget, "Old");

        // Act & Assert
        await Should.ThrowAsync<DomainException>(() => Mediator.Send(new MoveFundCommand(FundId(budget, "Food"), sequence)));
    }

    [Fact]
    public async Task MoveFund_WhenFundIsArchived_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food", "Rent");
        await ArchiveFundAsync(budget, "Food");

        // Act & Assert
        await Should.ThrowAsync<DomainException>(() => Mediator.Send(new MoveFundCommand(FundId(budget, "Food"), 0)));
    }

    [Fact]
    public async Task MoveFund_WhenFundIsOfAnotherUser_ShouldThrowAuthorizationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food", "Rent");

        await MockAuthenticatedUserAsync();

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() => Mediator.Send(new MoveFundCommand(FundId(budget, "Food"), 0)));
    }
}
