using BudgetManager.Application.Commands;
using BudgetManager.Application.Models;
using BudgetManager.Application.Queries;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class MoveBudgetTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    [Theory]
    [InlineData(0, new[] { "Third", "Budget", "Second" })]
    [InlineData(1, new[] { "Budget", "Third", "Second" })]
    [InlineData(2, new[] { "Budget", "Second", "Third" })]
    public async Task MoveBudget_WhenValid_ShouldListTheBudgetAtTheSequence(int sequence, string[] expected)
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();
        await CreateBudgetAsync(ledger.Id, "Second");
        var third = await CreateBudgetAsync(ledger.Id, "Third");

        // Act
        await Mediator.Send(new MoveBudgetCommand(third, sequence));

        // Assert
        (await Mediator.Send(new GetLedgerQuery(ledger.Id))).Budgets.Select(x => x.Name).ShouldBe(expected);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(3)]
    public async Task MoveBudget_WhenSequenceIsOutOfRange_ShouldThrowDomainException(int sequence)
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();
        await CreateBudgetAsync(ledger.Id, "Second");
        var third = await CreateBudgetAsync(ledger.Id, "Third");

        // Act & Assert
        await Should.ThrowAsync<DomainException>(() => Mediator.Send(new MoveBudgetCommand(third, sequence)));
    }

    [Fact]
    public async Task MoveBudget_WhenBudgetBelongsToAnotherUser_ShouldThrowAuthorizationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();

        await MockAuthenticatedUserAsync();

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() => Mediator.Send(new MoveBudgetCommand(ledger.Budgets.Single().Id, 0)));
    }

    private Task<Guid> CreateBudgetAsync(Guid ledgerId, string name)
        => Mediator.Send(new CreateBudgetCommand(ledgerId, name, [new CreateFundDTO("Fund")]));
}
