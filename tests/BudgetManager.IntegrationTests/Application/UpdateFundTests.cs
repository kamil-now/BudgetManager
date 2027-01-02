using BudgetManager.Application.Commands;
using BudgetManager.Application.Queries;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Models;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class UpdateFundTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    [Fact]
    public async Task UpdateFund_WhenValid_ShouldRenameIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food", "Rent");
        var food = FundId(budget, "Food");

        // Act
        await Mediator.Send(new UpdateFundCommand(food, "Groceries"));

        // Assert
        (await Mediator.Send(new GetBudgetQuery(budget.Id))).Funds.Single(x => x.Id == food).Name.ShouldBe("Groceries");
    }

    [Fact]
    public async Task UpdateFund_WhenNameIsUnchanged_ShouldNotConflictWithItself()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");

        // Act & Assert
        await Should.NotThrowAsync(() => Mediator.Send(new UpdateFundCommand(FundId(budget, "Food"), "Food")));
    }

    [Fact]
    public async Task UpdateFund_WhenNameIsInvalid_ShouldThrowValidationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");

        // Act & Assert
        await Should.ThrowAsync<ValidationException>(() => Mediator.Send(new UpdateFundCommand(FundId(budget, "Food"), "")));
    }

    [Fact]
    public async Task UpdateFund_WhenNameIsTaken_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food", "Rent");

        // Act & Assert
        await Should.ThrowAsync<DomainException>(() => Mediator.Send(new UpdateFundCommand(FundId(budget, "Food"), "Rent")));
    }

    [Fact]
    public async Task UpdateFund_WhenFundIsRenamed_ShouldKeepItsBalance()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");
        var food = FundId(budget, "Food");
        await SeedAllocationAsync(budget.Id, "EUR", DateTimeOffset.UtcNow, new FundAmount(food, 40));

        // Act
        await Mediator.Send(new UpdateFundCommand(food, "Groceries"));

        // Assert
        (await FundBalanceAsync(budget.Id, food)).ShouldBe(40);
    }

    [Fact]
    public async Task UpdateFund_WhenArchived_ShouldKeepItsBalance()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food", "Rent");
        var food = FundId(budget, "Food");
        await SeedAllocationAsync(budget.Id, "EUR", DateTimeOffset.UtcNow, new FundAmount(food, 20));

        // Act
        await Mediator.Send(new UpdateFundCommand(food, "Food", IsArchived: true));

        // Assert
        var fund = (await Mediator.Send(new GetBudgetQuery(budget.Id))).Funds.Single(x => x.Id == food);
        fund.IsArchived.ShouldBeTrue();
        fund.Balance.ShouldBe(new Balance([new Money(20, "EUR")]));
    }

    [Fact]
    public async Task UpdateFund_WhenArchived_ShouldListItLast()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food", "Rent", "Bills");

        // Act
        await Mediator.Send(new UpdateFundCommand(FundId(budget, "Food"), "Food", IsArchived: true));

        // Assert
        (await Mediator.Send(new GetBudgetQuery(budget.Id))).Funds.Select(x => x.Name).ShouldBe(["Rent", "Bills", "Food"]);
    }

    [Fact]
    public async Task UpdateFund_WhenArchivedFundIsRestored_ShouldListItFirst()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food", "Rent", "Bills");
        await ArchiveFundAsync(budget, "Bills");

        // Act
        await Mediator.Send(new UpdateFundCommand(FundId(budget, "Bills"), "Bills"));

        // Assert
        (await Mediator.Send(new GetBudgetQuery(budget.Id))).Funds.Select(x => x.Name).ShouldBe(["Bills", "Food", "Rent"]);
    }

    [Fact]
    public async Task UpdateFund_WhenArchivedFundIsRenamedWhileStayingArchived_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");
        await ArchiveFundAsync(budget, "Food");

        // Act & Assert
        await Should.ThrowAsync<DomainException>(() => Mediator.Send(new UpdateFundCommand(FundId(budget, "Food"), "Groceries", IsArchived: true)));
    }

    [Fact]
    public async Task UpdateFund_WhenOfAnotherUser_ShouldThrowAuthorizationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");

        await MockAuthenticatedUserAsync();

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() => Mediator.Send(new UpdateFundCommand(FundId(budget, "Food"), "Groceries")));
    }

    [Fact]
    public async Task UpdateFund_WhenArchivedWithAnOpenPosition_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (budget, _) = await SeedBudgetWithPositionAsync();

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => ArchiveFundAsync(budget, "Food"));
        ex.Message.ShouldBe("Fund Food has open investments and cannot be archived.");
    }
}
