using BudgetManager.Application.Commands;
using BudgetManager.Domain;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class DeletePositionTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    [Theory]
    [InlineData(null)]
    [InlineData(130)]
    public async Task DeletePosition_WhenOpen_Or_Closed_ShouldRemoveItWithItsBookedTransaction(int? closingValue)
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (budget, id) = await SeedBudgetWithPositionAsync();
        if (closingValue is { } value)
        {
            await ClosePositionAsync(id, value);
        }

        // Act
        await Mediator.Send(new DeletePositionCommand(id));

        // Assert
        (await DbContext.Positions.AnyAsync(x => x.Id == id)).ShouldBeFalse();
        (await DbContext.AccountTransactions.CountAsync(x => x.Account.BudgetId == budget.Id && !x.IsInitial)).ShouldBe(0);
        (await DbContext.Allocations.CountAsync(x => x.BudgetId == budget.Id)).ShouldBe(0);
    }

    [Fact]
    public async Task DeletePosition_WhenAccountIsArchived_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (budget, id) = await SeedBudgetWithPositionAsync();
        await ClosePositionAsync(id, 100);
        await Mediator.Send(new UpdateAccountCommand(budget.Accounts.Single().Id, "Cash", IsArchived: true));

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(new DeletePositionCommand(id)));
        ex.Message.ShouldBe("This operation is not allowed on an archived account.");
    }

    [Fact]
    public async Task DeletePosition_WhenAnIncomeIsLinked_ShouldKeepItWithoutTheLink()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (budget, id) = await SeedBudgetWithPositionAsync();
        var incomeId = await SeedPayoutAsync(budget.Accounts.Single().Id, id);

        // Act
        await Mediator.Send(new DeletePositionCommand(id));

        // Assert
        (await GetTransactionAsync(incomeId)).PositionId.ShouldBeNull();
    }
}
