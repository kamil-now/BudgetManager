using BudgetManager.Application.Commands;
using BudgetManager.Application.Models;
using BudgetManager.Application.Queries;
using BudgetManager.Application.Validators;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Enums;
using BudgetManager.Domain.Models;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class UpdateBudgetTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    [Fact]
    public async Task UpdateBudget_WhenValid_ShouldRenameIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        var budget = ledger.Budgets.Single();

        // Act
        await Mediator.Send(new UpdateBudgetCommand(budget.Id, "Home", [new(FundId(ledger, "Food"), "Food")]));

        // Assert
        (await Mediator.Send(new GetBudgetQuery(budget.Id))).Name.ShouldBe("Home");
    }

    [Fact]
    public async Task UpdateBudget_WhenFundIsRenamed_ShouldKeepItsIdAndMoney()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        var food = FundId(ledger, "Food");
        await IncomeAsync(ledger, 100);
        await SeedAllocationAsync(ledger.Id, "EUR", DateTimeOffset.UtcNow, new FundAmount(food, 40));

        // Act
        await Mediator.Send(new UpdateBudgetCommand(ledger.Budgets.Single().Id, "Budget", [new(food, "Groceries")]));

        // Assert
        var fund = (await Mediator.Send(new GetBudgetQuery(ledger.Budgets.Single().Id))).Funds.ShouldHaveSingleItem();
        fund.Id.ShouldBe(food);
        fund.Name.ShouldBe("Groceries");
        fund.Balance.GetValueOrDefault("EUR").ShouldBe(40);
    }

    [Fact]
    public async Task UpdateBudget_WhenFundsAreSwappedByName_ShouldRenameBoth()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent");
        var food = FundId(ledger, "Food");
        var rent = FundId(ledger, "Rent");

        // Act
        await Mediator.Send(new UpdateBudgetCommand(ledger.Budgets.Single().Id, "Budget", [new(food, "Rent"), new(rent, "Food")]));

        // Assert
        var funds = (await Mediator.Send(new GetBudgetQuery(ledger.Budgets.Single().Id))).Funds.ToDictionary(x => x.Id, x => x.Name);
        funds[food].ShouldBe("Rent");
        funds[rent].ShouldBe("Food");
    }

    [Fact]
    public async Task UpdateBudget_WhenFundHasNoId_ShouldAddIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");

        // Act
        await Mediator.Send(new UpdateBudgetCommand(ledger.Budgets.Single().Id, "Budget", [new(FundId(ledger, "Food"), "Food"), new(null, "Repairs")]));

        // Assert
        var funds = (await Mediator.Send(new GetBudgetQuery(ledger.Budgets.Single().Id))).Funds;
        funds.Select(x => x.Name).Order().ShouldBe(["Food", "Repairs"]);
    }

    [Fact]
    public async Task UpdateBudget_WhenFundsAreReordered_ShouldListThemInTheNewOrder()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent", "Bills");
        var budget = ledger.Budgets.Single();

        // Act
        await Mediator.Send(new UpdateBudgetCommand(budget.Id, "Budget",
            [new(FundId(ledger, "Bills"), "Bills"), new(FundId(ledger, "Food"), "Food"), new(FundId(ledger, "Rent"), "Rent")]));

        // Assert
        (await Mediator.Send(new GetBudgetQuery(budget.Id))).Funds.Select(x => x.Name).ShouldBe(["Bills", "Food", "Rent"]);
    }

    [Fact]
    public async Task UpdateBudget_WhenFundHasNoId_ShouldListItWhereItIsListed()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent");
        var budget = ledger.Budgets.Single();

        // Act
        await Mediator.Send(new UpdateBudgetCommand(budget.Id, "Budget",
            [new(FundId(ledger, "Food"), "Food"), new(null, "Repairs"), new(FundId(ledger, "Rent"), "Rent")]));

        // Assert
        (await Mediator.Send(new GetBudgetQuery(budget.Id))).Funds.Select(x => x.Name).ShouldBe(["Food", "Repairs", "Rent"]);
    }

    [Fact]
    public async Task UpdateBudget_WhenFundIsArchived_ShouldListItAfterTheArchivedFunds()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent", "Bills");
        var budget = ledger.Budgets.Single();
        await Mediator.Send(new UpdateBudgetCommand(budget.Id, "Budget",
            [new(FundId(ledger, "Food"), "Food"), new(FundId(ledger, "Rent"), "Rent"), new(FundId(ledger, "Bills"), "Bills", IsArchived: true)]));

        // Act
        await Mediator.Send(new UpdateBudgetCommand(budget.Id, "Budget",
            [new(FundId(ledger, "Food"), "Food", IsArchived: true), new(FundId(ledger, "Rent"), "Rent"), new(FundId(ledger, "Bills"), "Bills", IsArchived: true)]));

        // Assert
        (await Mediator.Send(new GetBudgetQuery(budget.Id))).Funds.Select(x => x.Name).ShouldBe(["Rent", "Bills", "Food"]);
    }

    [Fact]
    public async Task UpdateBudget_WhenArchivedFundIsListedBeforeActiveFunds_ShouldListItAfterThem()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent");
        var budget = ledger.Budgets.Single();

        // Act
        await Mediator.Send(new UpdateBudgetCommand(budget.Id, "Budget",
            [new(FundId(ledger, "Food"), "Food", IsArchived: true), new(FundId(ledger, "Rent"), "Rent")]));

        // Assert
        (await Mediator.Send(new GetBudgetQuery(budget.Id))).Funds.Select(x => x.Name).ShouldBe(["Rent", "Food"]);
    }

    [Fact]
    public async Task UpdateBudget_WhenArchivedFundIsLeftOut_ShouldKeepItsPlaceAmongArchivedFunds()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent", "Bills");
        var budget = ledger.Budgets.Single();
        await Mediator.Send(new UpdateBudgetCommand(budget.Id, "Budget",
            [new(FundId(ledger, "Food"), "Food", IsArchived: true), new(FundId(ledger, "Rent"), "Rent", IsArchived: true), new(FundId(ledger, "Bills"), "Bills")]));

        // Act
        await Mediator.Send(new UpdateBudgetCommand(budget.Id, "Budget", [new(FundId(ledger, "Bills"), "Bills")]));

        // Assert
        (await Mediator.Send(new GetBudgetQuery(budget.Id))).Funds.Select(x => x.Name).ShouldBe(["Bills", "Food", "Rent"]);
    }

    [Fact]
    public async Task UpdateBudget_WhenFundIsLeftOut_ShouldDeallocateItsMoney()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent");
        await IncomeAsync(ledger, 100);
        await SeedAllocationAsync(ledger.Id, "EUR", DateTimeOffset.UtcNow, new(FundId(ledger, "Food"), 20), new(FundId(ledger, "Rent"), 30));

        // Act
        await Mediator.Send(new UpdateBudgetCommand(ledger.Budgets.Single().Id, "Budget", [new(FundId(ledger, "Rent"), "Rent")]));

        // Assert
        (await UnallocatedAsync(ledger.Id)).ShouldBe(70);
    }

    [Fact]
    public async Task UpdateBudget_WhenFundIsLeftOut_ShouldDeleteItsAllocationSteps()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent");
        var food = FundId(ledger, "Food");
        var rent = FundId(ledger, "Rent");
        await IncomeAsync(ledger, 100);
        var allocation = await SeedAllocationAsync(ledger.Id, "EUR", DateTimeOffset.UtcNow, new(food, 20), new(rent, 30));

        // Act
        await Mediator.Send(new UpdateBudgetCommand(ledger.Budgets.Single().Id, "Budget", [new(rent, "Rent")]));

        // Assert
        (await StepsAsync(allocation)).ShouldHaveSingleItem().FundId.ShouldBe(rent);
    }

    [Fact]
    public async Task UpdateBudget_WhenFundWithPaidExpenseIsLeftOut_ShouldKeepTheExpenseWithoutFund()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent");
        var expense = await Mediator.Send(new CreateAccountTransactionCommand(
            ledger.Accounts.Single().Id, new(-20, "EUR"), DateTimeOffset.UtcNow, "Shop", FundId: FundId(ledger, "Food")));

        // Act
        await Mediator.Send(new UpdateBudgetCommand(ledger.Budgets.Single().Id, "Budget", [new(FundId(ledger, "Rent"), "Rent")]));

        // Assert
        (await EntityStore.GetAsync<AccountTransaction>(expense)).FundId.ShouldBeNull();
    }

    [Fact]
    public async Task UpdateBudget_WhenFundIsLeftOut_ShouldDeleteIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent");
        var food = FundId(ledger, "Food");

        // Act
        await Mediator.Send(new UpdateBudgetCommand(ledger.Budgets.Single().Id, "Budget", [new(FundId(ledger, "Rent"), "Rent")]));

        // Assert
        (await EntityStore.ExistsAsync<Fund>(x => x.Id == food)).ShouldBeFalse();
    }

    [Fact]
    public async Task UpdateBudget_WhenFundWithPaidExpenseIsLeftOut_ShouldDeallocateWhatIsLeftInIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent");
        var food = FundId(ledger, "Food");
        await IncomeAsync(ledger, 100);
        await SeedAllocationAsync(ledger.Id, "EUR", DateTimeOffset.UtcNow, new FundAmount(food, 50));
        await Mediator.Send(new CreateAccountTransactionCommand(ledger.Accounts.Single().Id, new(-20, "EUR"), DateTimeOffset.UtcNow, "Shop", FundId: food));

        // Act
        await Mediator.Send(new UpdateBudgetCommand(ledger.Budgets.Single().Id, "Budget", [new(FundId(ledger, "Rent"), "Rent")]));

        // Assert
        (await UnallocatedAsync(ledger.Id)).ShouldBe(80);
    }

    [Fact]
    public async Task UpdateBudget_WhenAllocationHadOnlyTheRemovedFund_ShouldDeleteTheAllocation()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent");
        await IncomeAsync(ledger, 100);
        var allocation = await SeedAllocationAsync(ledger.Id, "EUR", DateTimeOffset.UtcNow, new FundAmount(FundId(ledger, "Food"), 20));

        // Act
        await Mediator.Send(new UpdateBudgetCommand(ledger.Budgets.Single().Id, "Budget", [new(FundId(ledger, "Rent"), "Rent")]));

        // Assert
        (await EntityStore.ExistsAsync<Allocation>(x => x.Id == allocation)).ShouldBeFalse();
    }

    [Fact]
    public async Task UpdateBudget_WhenAllocationHadAnotherFundToo_ShouldKeepTheAllocationWithTheOtherFund()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent");
        var rent = FundId(ledger, "Rent");
        await IncomeAsync(ledger, 100);
        var allocation = await SeedAllocationAsync(ledger.Id, "EUR", DateTimeOffset.UtcNow, new(FundId(ledger, "Food"), 20), new(rent, 30));

        // Act
        await Mediator.Send(new UpdateBudgetCommand(ledger.Budgets.Single().Id, "Budget", [new(rent, "Rent")]));

        // Assert
        var rows = await EntityStore.GetAsync<FundTransaction>(x => x.AllocationId == allocation);
        rows.ShouldHaveSingleItem().FundId.ShouldBe(rent);
    }

    [Fact]
    public async Task UpdateBudget_WhenRemovedFundIsUsedByTemplate_ShouldThrowValidationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent");
        var budgetId = ledger.Budgets.Single().Id;
        var rent = FundId(ledger, "Rent");
        await CreateTemplateAsync(ledger.Id, "Salary",
            new AllocationStepDTO(FundId(ledger, "Food"), 0, AllocationType.Percent, 40),
            new AllocationStepDTO(rent, 1, AllocationType.Remainder));

        // Act & Assert
        await Should.ThrowAsync<ValidationException>(() => Mediator.Send(new UpdateBudgetCommand(budgetId, "Budget", [new(rent, "Rent")])));
    }

    [Fact]
    public async Task UpdateBudget_WhenRemovedFundIsUsedByATemplate_ShouldKeepTheFundAndTheTemplate()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent");
        var budgetId = ledger.Budgets.Single().Id;
        var food = FundId(ledger, "Food");
        var rent = FundId(ledger, "Rent");
        var template = await CreateTemplateAsync(ledger.Id, "Salary",
            new AllocationStepDTO(food, 0, AllocationType.Percent, 40),
            new AllocationStepDTO(rent, 1, AllocationType.Remainder));

        // Act
        await Should.ThrowAsync<ValidationException>(() => Mediator.Send(new UpdateBudgetCommand(budgetId, "Budget", [new(rent, "Rent")])));

        // Assert
        (await EntityStore.ExistsAsync<Fund>(x => x.Id == food)).ShouldBeTrue();
        (await EntityStore.ExistsAsync<LedgerAllocationTemplate>(x => x.Id == template)).ShouldBeTrue();
    }

    [Fact]
    public async Task UpdateBudget_WhenNameIsUnchanged_ShouldNotConflictWithItself()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");

        // Act & Assert
        await Should.NotThrowAsync(() => Mediator.Send(new UpdateBudgetCommand(ledger.Budgets.Single().Id, "Budget", [new(FundId(ledger, "Food"), "Food")])));
    }

    [Fact]
    public async Task UpdateBudget_WhenNameIsTakenByAnotherBudget_ShouldThrowConflictException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        var otherId = await Mediator.Send(new CreateBudgetCommand(ledger.Id, "Other", [new("Travel")]));
        var travel = (await Mediator.Send(new GetBudgetQuery(otherId))).Funds.Single().Id;

        // Act & Assert
        await Should.ThrowAsync<ConflictException>(() => Mediator.Send(new UpdateBudgetCommand(otherId, "Budget", [new(travel, "Travel")])));
    }

    [Fact]
    public async Task UpdateBudget_WhenFundsAreEmpty_ShouldThrowValidationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");

        // Act & Assert
        await Should.ThrowAsync<ValidationException>(() => Mediator.Send(new UpdateBudgetCommand(ledger.Budgets.Single().Id, "Budget", [])));
    }

    [Fact]
    public async Task UpdateBudget_WhenFundNamesRepeat_ShouldThrowValidationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");

        // Act & Assert
        await Should.ThrowAsync<ValidationException>(() => Mediator.Send(new UpdateBudgetCommand(
            ledger.Budgets.Single().Id, "Budget", [new(FundId(ledger, "Food"), "Food"), new(null, "Food")])));
    }

    [Fact]
    public async Task UpdateBudget_WhenFundIsArchived_ShouldKeepItsMoneyAndMarkItArchived()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent");
        var food = FundId(ledger, "Food");
        await IncomeAsync(ledger, 100);
        await SeedAllocationAsync(ledger.Id, "EUR", DateTimeOffset.UtcNow, new FundAmount(food, 20));

        // Act
        await Mediator.Send(new UpdateBudgetCommand(ledger.Budgets.Single().Id, "Budget",
            [new(food, "Food", IsArchived: true), new(FundId(ledger, "Rent"), "Rent")]));

        // Assert
        var fund = (await Mediator.Send(new GetBudgetQuery(ledger.Budgets.Single().Id))).Funds.Single(x => x.Id == food);
        fund.IsArchived.ShouldBeTrue();
        fund.Balance.ShouldBe(new Balance { ["EUR"] = 20 });
    }

    [Fact]
    public async Task UpdateBudget_WhenArchivedFundIsLeftOut_ShouldKeepIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent");
        var food = FundId(ledger, "Food");
        var rent = FundId(ledger, "Rent");
        await Mediator.Send(new UpdateBudgetCommand(ledger.Budgets.Single().Id, "Budget", [new(food, "Food", IsArchived: true), new(rent, "Rent")]));

        // Act
        await Mediator.Send(new UpdateBudgetCommand(ledger.Budgets.Single().Id, "Budget", [new(rent, "Rent")]));

        // Assert
        (await EntityStore.ExistsAsync<Fund>(x => x.Id == food && x.IsArchived)).ShouldBeTrue();
    }

    [Fact]
    public async Task UpdateBudget_WhenFundNameIsTakenByAnArchivedFund_ShouldAddIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        var food = FundId(ledger, "Food");

        // Act
        await Mediator.Send(new UpdateBudgetCommand(ledger.Budgets.Single().Id, "Budget", [new(food, "Food", IsArchived: true), new(null, "Food")]));

        // Assert
        (await Mediator.Send(new GetBudgetQuery(ledger.Budgets.Single().Id))).Funds
            .Select(x => (x.Name, x.IsArchived)).ShouldBe([("Food", true), ("Food", false)], ignoreOrder: true);
    }

    [Fact]
    public async Task UpdateBudget_WhenFundIsListedTwice_ShouldThrowValidationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        var food = FundId(ledger, "Food");

        // Act & Assert
        await Should.ThrowAsync<ValidationException>(() => Mediator.Send(new UpdateBudgetCommand(
            ledger.Budgets.Single().Id, "Budget", [new(food, "Food"), new(food, "Groceries")])));
    }

    [Fact]
    public async Task UpdateBudget_WhenFundBelongsToAnotherBudget_ShouldThrowValidationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        var otherId = await Mediator.Send(new CreateBudgetCommand(ledger.Id, "Other", [new("Travel")]));
        var travel = (await Mediator.Send(new GetBudgetQuery(otherId))).Funds.Single().Id;

        // Act & Assert
        await Should.ThrowAsync<ValidationException>(() => Mediator.Send(new UpdateBudgetCommand(
            ledger.Budgets.Single().Id, "Budget", [new(travel, "Travel")])));
    }

    [Fact]
    public async Task UpdateBudget_WhenBudgetBelongsToAnotherUser_ShouldThrowAuthorizationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");

        await MockAuthenticatedUserAsync();

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() => Mediator.Send(new UpdateBudgetCommand(
            ledger.Budgets.Single().Id, "Budget", [new(FundId(ledger, "Food"), "Food")])));
    }

    private Task<Guid> IncomeAsync(LedgerDTO ledger, decimal amount)
        => Mediator.Send(new CreateAccountTransactionCommand(ledger.Accounts.Single().Id, new(amount, "EUR"), DateTimeOffset.UtcNow, "Salary"));
}
