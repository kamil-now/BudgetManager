using BudgetManager.Application.Commands;
using BudgetManager.Application.Queries;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class CreateFundTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    [Fact]
    public async Task CreateFund_WhenValid_ShouldAddIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");

        // Act
        var fundId = await Mediator.Send(new CreateFundCommand(budget.Id, "Repairs"));

        // Assert
        var fund = await DbContext.Funds.AsNoTracking().SingleAsync(x => x.Id == fundId);
        fund.ShouldSatisfyAllConditions(
            x => x.Name.ShouldBe("Repairs"),
            x => x.BudgetId.ShouldBe(budget.Id),
            x => x.IsArchived.ShouldBeFalse());
    }

    [Fact]
    public async Task CreateFund_WhenFundsExist_ShouldListItFirst()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");

        // Act
        await Mediator.Send(new CreateFundCommand(budget.Id, "Repairs"));

        // Assert
        (await Mediator.Send(new GetBudgetQuery(budget.Id))).Funds.Select(x => x.Name).ShouldBe(["Repairs", "Food"]);
    }

    [Fact]
    public async Task CreateFund_WhenNameIsTakenInAnotherBudgetOfTheUser_ShouldAddIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        await SeedBudgetAsync("Food");
        var other = await SeedBudgetAsync("Rent");

        // Act
        await Mediator.Send(new CreateFundCommand(other.Id, "Food"));

        // Assert
        (await Mediator.Send(new GetBudgetQuery(other.Id))).Funds.Select(x => x.Name).ShouldBe(["Food", "Rent"]);
    }

    [Fact]
    public async Task CreateFund_WhenNameIsEmpty_ShouldThrowValidationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();

        // Act & Assert
        await Should.ThrowAsync<ValidationException>(() => Mediator.Send(new CreateFundCommand(budget.Id, "")));
    }

    [Fact]
    public async Task CreateFund_WhenNameIsTooLong_ShouldThrowValidationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();

        // Act & Assert
        await Should.ThrowAsync<ValidationException>(() => Mediator.Send(new CreateFundCommand(budget.Id, new string('a', Constants.MaxNameLength + 1))));
    }

    [Fact]
    public async Task CreateFund_WhenNameIsTaken_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");

        // Act & Assert
        await Should.ThrowAsync<DomainException>(() => Mediator.Send(new CreateFundCommand(budget.Id, "Food")));
    }

    [Fact]
    public async Task CreateFund_WhenNameIsTakenByAnArchivedFund_ShouldAddIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");
        await ArchiveFundAsync(budget, "Food");

        // Act
        await Mediator.Send(new CreateFundCommand(budget.Id, "Food"));

        // Assert
        (await Mediator.Send(new GetBudgetQuery(budget.Id))).Funds
            .Select(x => (x.Name, x.IsArchived)).ShouldBe([("Food", false), ("Food", true)]);
    }

    [Fact]
    public async Task CreateFund_WhenBudgetIsOfAnotherUser_ShouldThrowAuthorizationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();

        await MockAuthenticatedUserAsync();

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() => Mediator.Send(new CreateFundCommand(budget.Id, "Repairs")));
    }
}
