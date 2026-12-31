using BudgetManager.Application.Commands;
using BudgetManager.Domain;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class ReopenPositionTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    [Fact]
    public async Task ReopenPosition_WhenClosed_ShouldRemoveTheBookedTransaction()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (budget, id) = await SeedBudgetWithPositionAsync();
        await ClosePositionAsync(id, 130);

        // Act
        await Mediator.Send(new ReopenPositionCommand(id));

        // Assert
        var position = await GetPositionAsync(id);
        (position.IsClosed, position.ResultId).ShouldBe((false, null));
        (await DbContext.AccountTransactions.CountAsync(x => x.Account.BudgetId == budget.Id && !x.IsInitial)).ShouldBe(0);
        (await DbContext.Allocations.CountAsync(x => x.BudgetId == budget.Id)).ShouldBe(0);
    }

    [Fact]
    public async Task ReopenPosition_WhenFundIsArchived_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (budget, id) = await SeedBudgetWithPositionAsync();
        await ClosePositionAsync(id, 100);
        await ArchiveFundAsync(budget, "Food");

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(new ReopenPositionCommand(id)));
        ex.Message.ShouldBe("This operation is not allowed on an archived fund.");
    }
}
