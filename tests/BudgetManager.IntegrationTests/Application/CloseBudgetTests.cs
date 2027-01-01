using System.Text.Json;
using BudgetManager.Application.Commands;
using BudgetManager.Application.Queries;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class CloseBudgetTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    [Fact]
    public async Task CloseBudget_WhenOwned_ShouldSetItsSuccessor_And_NameIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");

        // Act
        var successor = await Mediator.Send(new CloseBudgetCommand(budget.Id, "Next", [new("Food")]));

        // Assert
        (await DbContext.Budgets.AsNoTracking().SingleAsync(x => x.Id == budget.Id)).SuccessorId.ShouldBe(successor);
        (await Mediator.Send(new GetBudgetQuery(successor))).Name.ShouldBe("Next");
    }

    [Fact]
    public async Task CloseBudget_WhenBudgetHasLayout_ShouldCopyItToSuccessor()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");
        await Mediator.Send(new UpdateDashboardCommand(budget.Id, UserPreferencesTestData.ThreeColumns));

        // Act
        var successor = await Mediator.Send(new CloseBudgetCommand(budget.Id, "Next", [new("Food")]));

        // Assert
        var dashboards = (await Mediator.Send(new GetUserPreferencesQuery())).Dashboards;
        JsonSerializer.Serialize(dashboards[successor]).ShouldBe(JsonSerializer.Serialize(UserPreferencesTestData.ThreeColumns));
    }

    [Fact]
    public async Task CloseBudget_WhenAccountOfInvestmentsPanelIsExcluded_ShouldCopyLayoutWithoutItsPanel()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");
        var excluded = await SeedAccountAsync(budget.Id);
        await Mediator.Send(new UpdateDashboardCommand(budget.Id, new([new(100,
        [
            new("accounts", 20), new("funds", 20), new("transactions", 20),
            new("investments", 20, budget.Accounts.Single().Id), new("investments", 20, excluded)
        ])])));

        // Act
        var successor = await Mediator.Send(new CloseBudgetCommand(budget.Id, "Next", [new("Food")], ExcludedAccountIds: [excluded]));

        // Assert
        var account = (await Mediator.Send(new GetBudgetQuery(successor))).Accounts.Single().Id;
        var dashboards = (await Mediator.Send(new GetUserPreferencesQuery())).Dashboards;
        dashboards[successor].Columns.Single().Panels.Select(x => (x.Name, x.Height, x.AccountId))
            .ShouldBe([("accounts", 20, null), ("funds", 20, null), ("transactions", 20, null), ("investments", 40, account)]);
    }

    [Fact]
    public async Task CloseBudget_WhenAccountsHaveBalances_ShouldOpenSuccessorAccountsWithThem()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budgetId = await Mediator.Send(new CreateBudgetCommand(
            "Budget",
            [new("Food")],
            [new(new(50, "EUR"), "Cash"), new(new(20, "USD"), "Card")],
            [new("Food", new(50, "EUR")), new("Food", new(20, "USD"))]));
        var budget = await Mediator.Send(new GetBudgetQuery(budgetId));
        await SeedIncomeAsync(budget.Accounts.Single(x => x.Name == "Cash").Id, amounts: new FundAmount(FundId(budget, "Food"), 100));
        await SeedExpenseAsync(budget.Accounts.Single(x => x.Name == "Cash").Id, FundId(budget, "Food"), 30);

        // Act
        var successor = await Mediator.Send(new CloseBudgetCommand(
            budgetId,
            "Next",
            [new("Food")],
            [new("Food", new(120, "EUR")), new("Food", new(20, "USD"))]));

        // Assert
        var accounts = (await Mediator.Send(new GetBudgetQuery(successor))).Accounts.ToArray();
        accounts.ShouldSatisfyAllConditions(
            x => x.Single(a => a.Name == "Cash").Balance.ShouldBe(new Balance([new Money(120, "EUR")])),
            x => x.Single(a => a.Name == "Card").Balance.ShouldBe(new Balance([new Money(20, "USD")])));
    }

    [Fact]
    public async Task CloseBudget_WhenAccountIsArchived_ShouldNotCopyIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budgetId = await Mediator.Send(new CreateBudgetCommand(
            "Budget",
            [new("Food")],
            [new(new(0, "EUR"), "Cash"), new(new(0, "EUR"), "Old")]));
        var budget = await Mediator.Send(new GetBudgetQuery(budgetId));
        await Mediator.Send(new UpdateAccountCommand(budget.Accounts.Single(x => x.Name == "Old").Id, "Old", IsArchived: true));

        // Act
        var successor = await Mediator.Send(new CloseBudgetCommand(budgetId, "Next", [new("Food")]));

        // Assert
        (await Mediator.Send(new GetBudgetQuery(successor))).Accounts.Select(x => x.Name).ShouldBe(["Cash"]);
    }

    [Fact]
    public async Task CloseBudget_WhenAccountIsExcluded_ShouldAllocateOnlyTheRest()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budgetId = await Mediator.Send(new CreateBudgetCommand(
            "Budget",
            [new("Food")],
            [new(new(50, "EUR"), "Cash"), new(new(20, "EUR"), "Card")],
            [new("Food", new(70, "EUR"))]));
        var card = (await Mediator.Send(new GetBudgetQuery(budgetId))).Accounts.Single(x => x.Name == "Card").Id;

        // Act
        var successor = await Mediator.Send(new CloseBudgetCommand(budgetId, "Next", [new("Food")], [new("Food", new(50, "EUR"))], [card]));

        // Assert
        var result = await Mediator.Send(new GetBudgetQuery(successor));
        result.Funds.Single().Balance.ShouldBe(new Balance([new Money(50, "EUR")]));
    }

    [Fact]
    public async Task CloseBudget_WhenItemsAreOrdered_ShouldKeepTheOrder()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budgetId = await Mediator.Send(new CreateBudgetCommand(
            "Budget",
            [new("Zeta"), new("Alpha")],
            [new(new(0, "EUR"), "Second"), new(new(0, "EUR"), "First")]));

        // Act
        var successor = await Mediator.Send(new CloseBudgetCommand(budgetId, "Next", [new("Zeta"), new("Alpha")]));

        // Assert
        var result = await Mediator.Send(new GetBudgetQuery(successor));
        result.ShouldSatisfyAllConditions(
            x => x.Accounts.Select(a => a.Name).ShouldBe(["Second", "First"]),
            x => x.Funds.Select(f => f.Name).ShouldBe(["Zeta", "Alpha"]));
    }

    [Fact]
    public async Task CloseBudget_WhenContinuedFundIsRenamed_ShouldCopyItsTemplates()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food", "Rent");
        await SeedTemplateAsync(budget.Id, "Salary", StepsOf(new FundAmount(FundId(budget, "Food"), 100)));

        // Act
        var successor = await Mediator.Send(new CloseBudgetCommand(budget.Id, "Next", [new("Groceries", FundId(budget, "Food"))]));

        // Assert
        var funds = (await Mediator.Send(new GetBudgetQuery(successor))).Funds;
        var templates = (await Mediator.Send(new GetAllocationTemplatesQuery(successor))).ToArray();
        templates.Select(x => x.Name).ShouldBe(["Salary"]);
        templates.Single().Steps.Select(x => x.FundId).ShouldBe([funds.Single(x => x.Name == "Groceries").Id]);
    }

    [Fact]
    public async Task CloseBudget_WhenBudgetHasHistory_ShouldNotCopyIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budgetId = await SeedDataAsync();

        // Act
        var successor = await Mediator.Send(new CloseBudgetCommand(budgetId, "Next", [new("Food")], [new("Food", new(90, "EUR"))]));

        // Assert
        var rows = await CountRowsAsync(successor);
        var initialBalances = await DbContext.AccountTransactions.CountAsync(x => x.Account.BudgetId == successor && x.IsInitial);
        rows.ShouldSatisfyAllConditions(
            x => x.AccountTransfers.ShouldBe(0),
            x => x.Allocations.ShouldBe(1),
            x => x.AccountTransactions.ShouldBe(initialBalances));
    }

    [Fact]
    public async Task CloseBudget_WhenAllocationIsIncomplete_ShouldThrowDomainException_And_KeepBudgetOpen()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budgetId = await SeedDataAsync();

        // Act & Assert
        await Should.ThrowAsync<DomainException>(() => Mediator.Send(new CloseBudgetCommand(budgetId, "Next", [new("Food")], [new("Food", new(1, "EUR"))])));
        (await DbContext.Budgets.AsNoTracking().SingleAsync(x => x.Id == budgetId)).SuccessorId.ShouldBeNull();
        (await Mediator.Send(new GetBudgetsQuery())).Count().ShouldBe(1);
    }

    [Fact]
    public async Task CloseBudget_WhenAlreadyClosed_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (closed, _) = await SeedClosedBudgetAsync();

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(new CloseBudgetCommand(closed, "Again", [new("Food")])));
        ex.Message.ShouldBe("This operation is not allowed on a closed budget.");
    }

    [Fact]
    public async Task CloseBudget_WhenNoActiveAccount_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");
        await Mediator.Send(new UpdateAccountCommand(budget.Accounts.Single().Id, "Cash", IsArchived: true));

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(new CloseBudgetCommand(budget.Id, "Next", [new("Food")])));
        ex.Message.ShouldBe("A budget needs an active account to be closed.");
    }

    [Fact]
    public async Task CloseBudget_WhenNameIsEmpty_ShouldThrowValidationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");

        // Act & Assert
        await Should.ThrowAsync<ValidationException>(() => Mediator.Send(new CloseBudgetCommand(budget.Id, "", [new("Food")])));
    }

    [Fact]
    public async Task CloseBudget_WhenNoFundIsGiven_ShouldThrowValidationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");

        // Act & Assert
        await Should.ThrowAsync<ValidationException>(() => Mediator.Send(new CloseBudgetCommand(budget.Id, "Next", [])));
    }

    [Fact]
    public async Task CloseBudget_WhenFundOfAnotherBudgetIsContinued_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");
        var other = await SeedBudgetAsync("Food");

        // Act & Assert
        await Should.ThrowAsync<DomainException>(() => Mediator.Send(new CloseBudgetCommand(budget.Id, "Next", [new("Food", FundId(other, "Food"))])));
    }

    [Fact]
    public async Task CloseBudget_WhenOfAnotherUser_ShouldThrowAuthorizationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");

        await MockAuthenticatedUserAsync();

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() => Mediator.Send(new CloseBudgetCommand(budget.Id, "Next", [new("Food")])));
        (await DbContext.Budgets.AsNoTracking().SingleAsync(x => x.Id == budget.Id)).SuccessorId.ShouldBeNull();
    }

    [Fact]
    public async Task CloseBudget_WhenItHasPositions_ShouldContinueTheOpenOnes_And_SkipTheClosedOnes()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedFundedBudgetAsync();
        var cash = budget.Accounts.Single().Id;
        var food = FundId(budget, "Food");
        await Mediator.Send(new UpdateAccountCommand(cash, "Cash", IsInvestmentAccount: true));
        var openId = await Mediator.Send(new CreatePositionCommand(cash, food, "Bond", PositionDate, new(100, "EUR"), [new(PositionDate, 1)]));
        await Mediator.Send(new UpdatePositionCommand(openId, cash, food, "Bond", PositionDate, new(100, "EUR"), 110, 19, EarlierPayouts: [new(PositionDate, 1)]));
        await SeedPayoutAsync(cash, openId);
        await ClosePositionAsync(await SeedPositionAsync(cash, food, 100, "Shares"), 100);
        var open = await GetPositionAsync(openId);

        // Act
        var successorId = await Mediator.Send(new CloseBudgetCommand(budget.Id, "Next", [new("Groceries", food)], [new("Groceries", new(205, "EUR"))]));

        // Assert
        var successor = await Mediator.Send(new GetBudgetQuery(successorId));
        var account = successor.Accounts.ShouldHaveSingleItem();
        account.IsInvestmentAccount.ShouldBeTrue();
        var copy = await DbContext.Positions.AsNoTracking().SingleAsync(x => x.Account.BudgetId == successorId);
        (copy.AccountId, copy.FundId, copy.Name, copy.OpenedOn, copy.OpeningValue, copy.CreatedAt)
            .ShouldBe((account.Id, FundId(successor, "Groceries"), "Bond", PositionDate, open.OpeningValue, open.CreatedAt));
        (copy.LastValue, copy.LastValueDate, copy.TaxPercent).ShouldBe((110, open.LastValueDate, 19));
        copy.EarlierPayouts.ShouldBe([new(PositionDate, 1), new(PositionDate.AddDays(30), 5)]);
    }

    [Fact]
    public async Task CloseBudget_WhenFundOfOpenPositionIsNotContinued_ShouldThrowDomainException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (budget, _) = await SeedBudgetWithPositionAsync();

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(new CloseBudgetCommand(
            budget.Id, "Next", [new("Food")], [new("Food", new(200, "EUR"))])));
        ex.Message.ShouldBe("Fund Food has to be continued, because it has the open investment Bond.");
    }

    [Fact]
    public async Task CloseBudget_WhenFundOfOpenPositionGetsLessThanInvested_ShouldThrowDomainException_And_KeepItOpen()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (budget, _) = await SeedBudgetWithPositionAsync();

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(new CloseBudgetCommand(
            budget.Id,
            "Next",
            [new("Food", FundId(budget, "Food")), new("Rent")],
            [new("Food", new(99, "EUR")), new("Rent", new(101, "EUR"))])));
        ex.Message.ShouldBe("Fund Food must keep at least 100.00 EUR for its open investments.");
        (await DbContext.Budgets.AsNoTracking().SingleAsync(x => x.Id == budget.Id)).SuccessorId.ShouldBeNull();
    }

    [Fact]
    public async Task CloseBudget_WhenAccountOfOpenPositionIsExcluded_ShouldLeaveThePositionOut()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (budget, _) = await SeedBudgetWithPositionAsync();
        await SeedAccountAsync(budget.Id);

        // Act
        var successorId = await Mediator.Send(new CloseBudgetCommand(budget.Id, "Next", [new("Rent")], ExcludedAccountIds: [budget.Accounts.Single().Id]));

        // Assert
        (await DbContext.Positions.AnyAsync(x => x.Account.BudgetId == successorId)).ShouldBeFalse();
    }
}
