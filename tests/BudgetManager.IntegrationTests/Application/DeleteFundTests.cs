using BudgetManager.Application.Commands;
using BudgetManager.Application.Models;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Enums;
using BudgetManager.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class DeleteFundTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    [Fact]
    public async Task DeleteFund_WhenUnused_ShouldRemoveIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food", "Rent");
        var food = FundId(budget, "Food");

        // Act
        await Mediator.Send(new DeleteFundCommand(food));

        // Assert
        (await DbContext.Funds.AnyAsync(x => x.Id == food)).ShouldBeFalse();
        (await DbContext.Funds.AnyAsync(x => x.Id == FundId(budget, "Rent"))).ShouldBeTrue();
    }

    [Fact]
    public async Task DeleteFund_WhenLastFund_ShouldRemoveIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");
        var food = FundId(budget, "Food");

        // Act
        await Mediator.Send(new DeleteFundCommand(food));

        // Assert
        (await DbContext.Funds.AnyAsync(x => x.BudgetId == budget.Id)).ShouldBeFalse();
    }

    [Theory]
    [InlineData("template", "A fund used by an allocation template cannot be deleted, archive it instead.")]
    [InlineData("allocation", "A fund used by an allocation cannot be deleted, archive it instead.")]
    [InlineData("expense", "A fund used by an expense cannot be deleted, archive it instead.")]
    [InlineData("position", "A fund used by an investment cannot be deleted, archive it instead.")]
    public async Task DeleteFund_WhenUsed_ShouldThrowDomainException(string usage, string message)
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food", "Rent");
        var food = FundId(budget, "Food");
        switch (usage)
        {
            case "template":
                await SeedTemplateAsync(budget.Id, "Salary", new AllocationStepDTO(food, 0, AllocationStepType.Remainder));
                break;
            case "allocation":
                await SeedAllocationAsync(budget.Id, "EUR", DateTimeOffset.UtcNow, new FundAmount(food, 20));
                break;
            case "position":
                var cash = budget.Accounts.Single().Id;
                var incomeId = await SeedIncomeAsync(cash, amounts: new FundAmount(food, 100));
                await ClosePositionAsync(await SeedPositionAsync(cash, food), 100);
                await Mediator.Send(new DeleteAccountTransactionCommand(cash, incomeId));
                break;
            default:
                await SeedExpenseAsync(budget.Accounts.Single().Id, food, 20);
                break;
        }

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(new DeleteFundCommand(food)));
        ex.Message.ShouldBe(message);
        (await DbContext.Funds.AnyAsync(x => x.Id == food)).ShouldBeTrue();
    }

    [Fact]
    public async Task DeleteFund_WhenOfAnotherUser_ShouldThrowAuthorizationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");

        await MockAuthenticatedUserAsync();

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() => Mediator.Send(new DeleteFundCommand(FundId(budget, "Food"))));
    }
}
