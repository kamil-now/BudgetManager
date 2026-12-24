using BudgetManager.Application.Commands;
using BudgetManager.Application.Models;
using BudgetManager.Application.Queries;
using BudgetManager.Application.Validators;
using BudgetManager.Domain.Enums;
using BudgetManager.Domain.Models;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class GetLedgerFeedTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private static readonly DateTimeOffset Today = new(2026, 6, 15, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task GetLedgerFeed_WhenLedgerHasEveryKindOfItem_ShouldReturnOneItemOfEachTypeNewestFirst()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        var cash = ledger.Accounts.Single().Id;
        var card = await Mediator.Send(new CreateAccountCommand(ledger.Id, new(0, "EUR"), "Card"));
        var income = await IncomeAsync(cash, FundId(ledger, "Food"), 100, Today.AddDays(-5));
        var expense = await ExpenseAsync(cash, FundId(ledger, "Food"), 40, Today.AddDays(-4));
        var transfer = await Mediator.Send(new CreateAccountTransferCommand(cash, card, new(10, "EUR"), Today.AddDays(-3), "Move"));
        var exchange = await Mediator.Send(new CreateCurrencyExchangeCommand(cash, null, new(11, "USD"), new(10, "EUR"), Today.AddDays(-2), "Exchange"));
        var allocation = await SeedAllocationAsync(ledger.Id, "EUR", Today.AddDays(-1), new FundAmount(FundId(ledger, "Food"), 20));

        // Act
        var result = await Mediator.Send(new GetLedgerFeedQuery(ledger.Id, new()));

        // Assert
        result.Items.Select(x => (x.Id, x.Type)).ShouldBe([
            (allocation, FeedItemType.Allocation),
            (exchange, FeedItemType.Exchange),
            (transfer, FeedItemType.Transfer),
            (expense, FeedItemType.Expense),
            (income, FeedItemType.Income)]);
    }

    [Fact]
    public async Task GetLedgerFeed_WhenTypesAreSet_ShouldReturnOnlyItemsOfThoseTypes()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        var cash = ledger.Accounts.Single().Id;
        var income = await IncomeAsync(cash, FundId(ledger, "Food"), 100);
        await ExpenseAsync(cash, FundId(ledger, "Food"), 40);
        var allocation = await AllocationAsync(ledger, new FundAmount(FundId(ledger, "Food"), 20));

        // Act
        var result = await Mediator.Send(new GetLedgerFeedQuery(ledger.Id, new() { Types = [FeedItemType.Income, FeedItemType.Allocation] }));

        // Assert
        result.Items.Select(x => x.Id).ShouldBe([allocation, income], ignoreOrder: true);
    }

    [Theory]
    [InlineData("groceries")]
    [InlineData("GROCER")]
    [InlineData("cash")]
    public async Task GetLedgerFeed_WhenSearchMatchesTitleOrAccount_ShouldReturnMatchingItemsIgnoringCase(string search)
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        var cash = ledger.Accounts.Single().Id;
        var card = await Mediator.Send(new CreateAccountCommand(ledger.Id, new(0, "EUR"), "Card"));
        var groceries = await Mediator.Send(new CreateExpenseCommand(new(-30, "EUR"), cash, FundId(ledger, "Food"), Today, "Groceries"));
        await Mediator.Send(new CreateExpenseCommand(new(-10, "EUR"), card, FundId(ledger, "Food"), Today, "Bus"));

        // Act
        var result = await Mediator.Send(new GetLedgerFeedQuery(ledger.Id, new() { Search = search }));

        // Assert
        result.Items.ShouldHaveSingleItem().Id.ShouldBe(groceries);
    }

    [Fact]
    public async Task GetLedgerFeed_WhenSearchMatchesFundName_ShouldReturnItsAllocations()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent");
        var rent = await AllocationAsync(ledger, new FundAmount(FundId(ledger, "Rent"), 20));
        await AllocationAsync(ledger, new FundAmount(FundId(ledger, "Food"), 20));

        // Act
        var result = await Mediator.Send(new GetLedgerFeedQuery(ledger.Id, new() { Search = "ren" }));

        // Assert
        result.Items.ShouldHaveSingleItem().Id.ShouldBe(rent);
    }

    [Fact]
    public async Task GetLedgerFeed_WhenSearchHasLikeWildcards_ShouldMatchThemLiterally()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();
        var cash = ledger.Accounts.Single().Id;
        var discount = await Mediator.Send(new CreateExpenseCommand(new(-30, "EUR"), cash, FundId(ledger, "Food"), Today, "50% off"));
        await Mediator.Send(new CreateExpenseCommand(new(-10, "EUR"), cash, FundId(ledger, "Food"), Today, "50 off"));

        // Act
        var result = await Mediator.Send(new GetLedgerFeedQuery(ledger.Id, new() { Search = "0%" }));

        // Assert
        result.Items.ShouldHaveSingleItem().Id.ShouldBe(discount);
    }

    [Fact]
    public async Task GetLedgerFeed_WhenAccountIdIsSet_ShouldReturnOnlyAccountItemsTouchingIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        var cash = ledger.Accounts.Single().Id;
        var card = await Mediator.Send(new CreateAccountCommand(ledger.Id, new(0, "EUR"), "Card"));
        var savings = await SeedAccountAsync(ledger.Id);
        await IncomeAsync(cash, FundId(ledger, "Food"), 100);
        var cardIncome = await IncomeAsync(card, FundId(ledger, "Food"), 50);
        var intoCard = await Mediator.Send(new CreateAccountTransferCommand(cash, card, new(10, "EUR"), Today, "Into card"));
        var outOfCard = await Mediator.Send(new CreateAccountTransferCommand(card, savings, new(5, "EUR"), Today, "Out of card"));
        await Mediator.Send(new CreateAccountTransferCommand(cash, savings, new(5, "EUR"), Today, "Elsewhere"));
        await AllocationAsync(ledger, new FundAmount(FundId(ledger, "Food"), 20));

        // Act
        var result = await Mediator.Send(new GetLedgerFeedQuery(ledger.Id, new() { AccountId = card }));

        // Assert
        result.Items.Select(x => x.Id).ShouldBe([cardIncome, intoCard, outOfCard], ignoreOrder: true);
    }

    [Fact]
    public async Task GetLedgerFeed_WhenBudgetIdIsSet_ShouldReturnItsFundItemsAndIncomesAllocatedIntoIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var seeded = await SeedLedgerAsync("Food");
        await Mediator.Send(new CreateBudgetCommand(seeded.Id, "Other", [new CreateFundDTO("Travel")]));
        var ledger = await Mediator.Send(new GetLedgerQuery(seeded.Id));
        var cash = ledger.Accounts.Single().Id;
        var budget = ledger.Budgets.Single(x => x.Name == "Budget").Id;
        var allocatedToBudget = await IncomeAsync(cash, FundId(ledger, "Food"), 100);
        await IncomeAsync(cash, FundId(ledger, "Travel"), 100);
        var standalone = await AllocationAsync(ledger, new FundAmount(FundId(ledger, "Food"), 20));
        await AllocationAsync(ledger, new FundAmount(FundId(ledger, "Travel"), 20));

        // Act
        var result = await Mediator.Send(new GetLedgerFeedQuery(ledger.Id, new() { BudgetId = budget }));

        // Assert
        result.Items.Select(x => x.Id).ShouldBe([allocatedToBudget, standalone], ignoreOrder: true);
    }

    [Fact]
    public async Task GetLedgerFeed_WhenFundIdIsSet_ShouldReturnItsFundItemsAndIncomesAllocatedIntoIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent");
        var cash = ledger.Accounts.Single().Id;
        var allocatedToFood = await IncomeAsync(cash, FundId(ledger, "Food"), 100);
        var food = await AllocationAsync(ledger, new FundAmount(FundId(ledger, "Food"), 20));
        await AllocationAsync(ledger, new FundAmount(FundId(ledger, "Rent"), 20));

        // Act
        var result = await Mediator.Send(new GetLedgerFeedQuery(ledger.Id, new() { FundId = FundId(ledger, "Food") }));

        // Assert
        result.Items.Select(x => x.Id).ShouldBe([allocatedToFood, food], ignoreOrder: true);
    }

    [Fact]
    public async Task GetLedgerFeed_WhenFundBelongsToAnotherBudgetThanBudgetId_ShouldReturnNothing()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var seeded = await SeedLedgerAsync("Food");
        await Mediator.Send(new CreateBudgetCommand(seeded.Id, "Other", [new CreateFundDTO("Travel")]));
        var ledger = await Mediator.Send(new GetLedgerQuery(seeded.Id));
        await AllocationAsync(ledger, new FundAmount(FundId(ledger, "Food"), 20));
        var other = ledger.Budgets.Single(x => x.Name == "Other").Id;

        // Act
        var result = await Mediator.Send(new GetLedgerFeedQuery(ledger.Id, new() { BudgetId = other, FundId = FundId(ledger, "Food") }));

        // Assert
        result.ShouldSatisfyAllConditions(
            x => x.Items.ShouldBeEmpty(),
            x => x.Total.ShouldBe(0));
    }

    [Fact]
    public async Task GetLedgerFeed_WhenIncomeIsAllocated_ShouldNestItsAllocationsInsteadOfListingThem()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent");
        var cash = ledger.Accounts.Single().Id;
        var budget = ledger.Budgets.Single(x => x.Name == "Budget").Id;
        var income = await SeedIncomeAsync(cash, Today, new(FundId(ledger, "Food"), 50), new(FundId(ledger, "Rent"), 50));

        // Act
        var result = await Mediator.Send(new GetLedgerFeedQuery(ledger.Id, new()));

        // Assert
        var item = result.Items.ShouldHaveSingleItem();
        item.ShouldSatisfyAllConditions(
            x => x.Id.ShouldBe(income),
            x => x.Allocated.ShouldBe(100),
            x => x.FundTransactions.Select(a => (a.FundName, a.BudgetId, a.BudgetName, a.Value)).ShouldBe([
                ("Food", budget, "Budget", new Money(50, "EUR")),
                ("Rent", budget, "Budget", new Money(50, "EUR"))], ignoreOrder: true));
    }

    [Fact]
    public async Task GetLedgerFeed_WhenExpenseIsPaidFromFund_ShouldCarryTheFundAndItsBudget()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        var expense = await ExpenseAsync(ledger.Accounts.Single().Id, FundId(ledger, "Food"), 30);

        // Act
        var result = await Mediator.Send(new GetLedgerFeedQuery(ledger.Id, new()));

        // Assert
        var item = result.Items.ShouldHaveSingleItem();
        item.ShouldSatisfyAllConditions(
            x => x.Id.ShouldBe(expense),
            x => x.Type.ShouldBe(FeedItemType.Expense),
            x => x.FundId.ShouldBe(FundId(ledger, "Food")),
            x => x.FundName.ShouldBe("Food"),
            x => x.BudgetId.ShouldBe(ledger.Budgets.Single().Id),
            x => x.BudgetName.ShouldBe("Budget"),
            x => x.Allocated.ShouldBe(0),
            x => x.FundTransactions.ShouldBeEmpty());
    }

    [Fact]
    public async Task GetLedgerFeed_WhenFundIdIsSet_ShouldReturnExpensesPaidFromIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent");
        var cash = ledger.Accounts.Single().Id;
        var paidFromFood = await ExpenseAsync(cash, FundId(ledger, "Food"), 30);
        await ExpenseAsync(cash, FundId(ledger, "Rent"), 40);

        // Act
        var result = await Mediator.Send(new GetLedgerFeedQuery(ledger.Id, new() { FundId = FundId(ledger, "Food") }));

        // Assert
        result.Items.ShouldHaveSingleItem().Id.ShouldBe(paidFromFood);
    }

    [Fact]
    public async Task GetLedgerFeed_WhenBudgetIdIsSet_ShouldReturnExpensesPaidFromItsFunds()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var seeded = await SeedLedgerAsync("Food");
        await Mediator.Send(new CreateBudgetCommand(seeded.Id, "Other", [new CreateFundDTO("Travel")]));
        var ledger = await Mediator.Send(new GetLedgerQuery(seeded.Id));
        var cash = ledger.Accounts.Single().Id;
        var paid = await ExpenseAsync(cash, FundId(ledger, "Food"), 30);
        await ExpenseAsync(cash, FundId(ledger, "Travel"), 40);

        // Act
        var result = await Mediator.Send(new GetLedgerFeedQuery(ledger.Id, new() { BudgetId = ledger.Budgets.Single(x => x.Name == "Budget").Id }));

        // Assert
        result.Items.ShouldHaveSingleItem().Id.ShouldBe(paid);
    }

    [Fact]
    public async Task GetLedgerFeed_WhenSearchMatchesFundNameOfPaidExpense_ShouldReturnIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent");
        var cash = ledger.Accounts.Single().Id;
        var paid = await ExpenseAsync(cash, FundId(ledger, "Rent"), 30);
        await ExpenseAsync(cash, FundId(ledger, "Food"), 40);

        // Act
        var result = await Mediator.Send(new GetLedgerFeedQuery(ledger.Id, new() { Search = "ren" }));

        // Assert
        result.Items.ShouldHaveSingleItem().Id.ShouldBe(paid);
    }

    [Fact]
    public async Task GetLedgerFeed_WhenAllocationHasSeveralFunds_ShouldReturnOneItemWithTheLines()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent");
        var allocation = await AllocationAsync(ledger, new(FundId(ledger, "Food"), 20), new(FundId(ledger, "Rent"), 30));

        // Act
        var result = await Mediator.Send(new GetLedgerFeedQuery(ledger.Id, new()));

        // Assert
        var item = result.Items.ShouldHaveSingleItem();
        item.ShouldSatisfyAllConditions(
            x => x.Id.ShouldBe(allocation),
            x => x.Type.ShouldBe(FeedItemType.Allocation),
            x => x.Value.ShouldBe(new Money(50, "EUR")),
            x => x.BudgetName.ShouldBe("Budget"),
            x => x.FundName.ShouldBe("Food, Rent"),
            x => x.IsInitial.ShouldBeFalse(),
            x => x.FundTransactions.Select(a => (a.FundName, a.Value)).ShouldBe([
                ("Food", new Money(20, "EUR")),
                ("Rent", new Money(30, "EUR"))], ignoreOrder: true));
    }

    [Fact]
    public async Task GetLedgerFeed_WhenAllocationMovesMoneyBetweenFunds_ShouldReturnItWithItsNegativeLine()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent");
        var move = await AllocationAsync(ledger, new(FundId(ledger, "Food"), -20), new(FundId(ledger, "Rent"), 20));

        // Act
        var result = await Mediator.Send(new GetLedgerFeedQuery(ledger.Id, new()));

        // Assert
        result.Items.ShouldHaveSingleItem().ShouldSatisfyAllConditions(
            x => x.Id.ShouldBe(move),
            x => x.Value.ShouldBe(new Money(0, "EUR")),
            x => x.FundTransactions.Select(a => (a.FundName, a.Value)).ShouldBe([
                ("Food", new Money(-20, "EUR")),
                ("Rent", new Money(20, "EUR"))], ignoreOrder: true));
    }

    [Fact]
    public async Task GetLedgerFeed_WhenAllocationHasTitle_ShouldReturnIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        await Mediator.Send(new CreateAllocationCommand(ledger.Id, 10, "EUR", [new(FundId(ledger, "Food"), 0, AllocationStepType.Remainder)], Today, "initial"));

        // Act
        var result = await Mediator.Send(new GetLedgerFeedQuery(ledger.Id, new() { Types = [FeedItemType.Allocation] }));

        // Assert
        result.Items.ShouldHaveSingleItem().Title.ShouldBe("initial");
    }

    [Fact]
    public async Task GetLedgerFeed_WhenTypesAreAllocation_ShouldNotListAllocationsOfIncomes()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        await IncomeAsync(ledger.Accounts.Single().Id, FundId(ledger, "Food"), 100);

        // Act
        var result = await Mediator.Send(new GetLedgerFeedQuery(ledger.Id, new() { Types = [FeedItemType.Allocation] }));

        // Assert
        result.Items.ShouldBeEmpty();
    }

    [Fact]
    public async Task GetLedgerFeed_WhenFundIsArchived_ShouldStillReturnItsRows()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        var allocation = await AllocationAsync(ledger, new FundAmount(FundId(ledger, "Food"), 10));
        var budget = ledger.Budgets.Single();
        await Mediator.Send(new UpdateBudgetCommand(budget.Id, budget.Name, [new UpdateFundDTO(FundId(ledger, "Food"), "Food", IsArchived: true)]));

        // Act
        var result = await Mediator.Send(new GetLedgerFeedQuery(ledger.Id, new()));

        // Assert
        result.Items.ShouldHaveSingleItem().Id.ShouldBe(allocation);
    }

    [Fact]
    public async Task GetLedgerFeed_WhenFundIdIsSet_ShouldReturnAllocationsWithALineInIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food", "Rent", "Fun");
        var both = await AllocationAsync(ledger, new(FundId(ledger, "Food"), 20), new(FundId(ledger, "Rent"), 30));
        await AllocationAsync(ledger, new FundAmount(FundId(ledger, "Fun"), 10));

        // Act
        var result = await Mediator.Send(new GetLedgerFeedQuery(ledger.Id, new() { FundId = FundId(ledger, "Rent") }));

        // Assert
        var item = result.Items.ShouldHaveSingleItem();
        item.Id.ShouldBe(both);
        item.FundTransactions.Count().ShouldBe(2);
    }

    [Fact]
    public async Task GetLedgerFeed_WhenLedgerHasInitialAllocation_ShouldReturnItMarkedAsOpeningRow()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledgerId = await Mediator.Send(new CreateLedgerCommand(
            $"Ledger {Guid.NewGuid()}",
            [new CreateBudgetDTO("Budget", [new CreateFundDTO("Food"), new CreateFundDTO("Rent")])],
            [new CreateAccountDTO(new(100, "EUR"), "Cash")],
            [new InitialFundAmountDTO("Budget", "Food", new(60, "EUR")), new InitialFundAmountDTO("Budget", "Rent", new(40, "EUR"))]));

        // Act
        var result = await Mediator.Send(new GetLedgerFeedQuery(ledgerId, new() { Types = [FeedItemType.Allocation] }));

        // Assert
        result.Items.ShouldHaveSingleItem().ShouldSatisfyAllConditions(
            x => x.IsInitial.ShouldBeTrue(),
            x => x.Value.ShouldBe(new Money(100, "EUR")),
            x => x.FundTransactions.Count().ShouldBe(2));
    }

    [Fact]
    public async Task GetLedgerFeed_WhenMoneyIsTransferred_ShouldReturnTransferFromSourceToTarget()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();
        var cash = ledger.Accounts.Single().Id;
        var card = await Mediator.Send(new CreateAccountCommand(ledger.Id, new(0, "EUR"), "Card"));
        var transfer = await Mediator.Send(new CreateAccountTransferCommand(cash, card, new(50, "EUR"), Today, "Move"));

        // Act
        var result = await Mediator.Send(new GetLedgerFeedQuery(ledger.Id, new()));

        // Assert
        result.Items.ShouldHaveSingleItem().ShouldSatisfyAllConditions(
            x => x.Id.ShouldBe(transfer),
            x => x.Type.ShouldBe(FeedItemType.Transfer),
            x => x.AccountId.ShouldBe(cash),
            x => x.AccountName.ShouldBe("Cash"),
            x => x.TargetAccountId.ShouldBe(card),
            x => x.TargetAccountName.ShouldBe("Card"),
            x => x.Value.ShouldBe(new Money(50, "EUR")),
            x => x.Received.ShouldBeNull(),
            x => x.Title.ShouldBe("Move"));
    }

    [Fact]
    public async Task GetLedgerFeed_WhenCurrencyIsExchanged_ShouldReturnExchangeWithSentAndReceived()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();
        var cash = ledger.Accounts.Single().Id;
        var exchange = await Mediator.Send(new CreateCurrencyExchangeCommand(cash, null, new(110, "USD"), new(100, "EUR"), Today, "Exchange"));

        // Act
        var result = await Mediator.Send(new GetLedgerFeedQuery(ledger.Id, new()));

        // Assert
        result.Items.ShouldHaveSingleItem().ShouldSatisfyAllConditions(
            x => x.Id.ShouldBe(exchange),
            x => x.Type.ShouldBe(FeedItemType.Exchange),
            x => x.AccountId.ShouldBe(cash),
            x => x.TargetAccountId.ShouldBe(cash),
            x => x.Value.ShouldBe(new Money(100, "EUR")),
            x => x.Received.ShouldBe(new Money(110, "USD")));
    }

    [Fact]
    public async Task GetLedgerFeed_WhenTransactionIsInitial_ShouldReturnItAsMarkedIncome()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();
        await Mediator.Send(new CreateAccountCommand(ledger.Id, new(50, "EUR"), "Card"));

        // Act
        var result = await Mediator.Send(new GetLedgerFeedQuery(ledger.Id, new()));

        // Assert
        result.Items.ShouldHaveSingleItem().ShouldSatisfyAllConditions(
            x => x.Type.ShouldBe(FeedItemType.Income),
            x => x.IsInitial.ShouldBeTrue(),
            x => x.Value.ShouldBe(new Money(50, "EUR")));
    }

    [Fact]
    public async Task GetLedgerFeed_WhenFromAndToAreSet_ShouldReturnOnlyItemsInRange()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();
        var cash = ledger.Accounts.Single().Id;
        await IncomeAsync(cash, FundId(ledger, "Food"), 10, Today.AddDays(-10));
        var inRange = await IncomeAsync(cash, FundId(ledger, "Food"), 20, Today);
        await IncomeAsync(cash, FundId(ledger, "Food"), 30, Today.AddDays(10));

        // Act
        var result = await Mediator.Send(new GetLedgerFeedQuery(ledger.Id, new() { From = Today.AddDays(-1), To = Today.AddDays(1) }));

        // Assert
        result.Items.ShouldHaveSingleItem().Id.ShouldBe(inRange);
    }

    [Fact]
    public async Task GetLedgerFeed_WhenOffsetAndLimitAreSet_ShouldReturnThatPageWithTheTotal()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();
        var cash = ledger.Accounts.Single().Id;
        var ids = new List<Guid>();
        for (var day = 0; day < 5; day++)
        {
            ids.Add(await IncomeAsync(cash, FundId(ledger, "Food"), 10 + day, Today.AddDays(-day)));
        }

        // Act
        var result = await Mediator.Send(new GetLedgerFeedQuery(ledger.Id, new() { Offset = 1, Limit = 2 }));

        // Assert
        result.ShouldSatisfyAllConditions(
            x => x.Items.Select(i => i.Id).ShouldBe([ids[1], ids[2]]),
            x => x.Total.ShouldBe(5),
            x => x.Offset.ShouldBe(1),
            x => x.Limit.ShouldBe(2));
    }

    [Fact]
    public async Task GetLedgerFeed_WhenItemsShareTheirDate_ShouldPageThemInAStableOrder()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync("Food");
        var cash = ledger.Accounts.Single().Id;
        for (var i = 0; i < 4; i++)
        {
            await IncomeAsync(cash, FundId(ledger, "Food"), 10 + i);
            await AllocationAsync(ledger, new FundAmount(FundId(ledger, "Food"), 1 + i));
        }
        var all = await Mediator.Send(new GetLedgerFeedQuery(ledger.Id, new()));

        // Act
        var pages = new List<Guid>();
        for (var offset = 0; offset < all.Total; offset += 3)
        {
            var page = await Mediator.Send(new GetLedgerFeedQuery(ledger.Id, new() { Offset = offset, Limit = 3 }));
            pages.AddRange(page.Items.Select(x => x.Id));
        }

        // Assert
        pages.ShouldBe(all.Items.Select(x => x.Id));
    }

    [Fact]
    public async Task GetLedgerFeed_WhenFromIsLaterThanTo_ShouldThrowValidationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();

        // Act & Assert
        await Should.ThrowAsync<ValidationException>(() =>
            Mediator.Send(new GetLedgerFeedQuery(ledger.Id, new() { From = Today, To = Today.AddDays(-1) })));
    }

    public sealed class InvalidFilters : TheoryData<LedgerFeedFiltersDTO, string>
    {
        public InvalidFilters()
        {
            Add(new() { Offset = -1 }, "Offset must be greater than or equal zero.");
            Add(new() { Limit = 0 }, "Limit must be between 1 and 200.");
            Add(new() { Limit = 201 }, "Limit must be between 1 and 200.");
            Add(new() { Search = new string('a', 101) }, "Search value is too long. Max length is 100.");
            Add(new() { Types = [(FeedItemType)9] }, "Type '9' is not valid.");
        }
    }

    [Theory]
    [ClassData(typeof(InvalidFilters))]
    public async Task GetLedgerFeed_WhenFiltersAreInvalid_ShouldThrowValidationException(LedgerFeedFiltersDTO filters, string expectedError)
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();

        // Act & Assert
        var ex = await Should.ThrowAsync<ValidationException>(() => Mediator.Send(new GetLedgerFeedQuery(ledger.Id, filters)));
        ex.Message.ShouldBe(expectedError);
    }

    [Fact]
    public async Task GetLedgerFeed_WhenLedgerBelongsToAnotherUser_ShouldThrowAuthorizationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var ledger = await SeedLedgerAsync();

        await MockAuthenticatedUserAsync();

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() => Mediator.Send(new GetLedgerFeedQuery(ledger.Id, new())));
    }

    private Task<Guid> IncomeAsync(Guid accountId, Guid fundId, decimal amount, DateTimeOffset? date = null)
        => SeedIncomeAsync(accountId, date ?? Today, new FundAmount(fundId, amount));

    private Task<Guid> ExpenseAsync(Guid accountId, Guid fundId, decimal amount, DateTimeOffset? date = null)
        => SeedExpenseAsync(accountId, fundId, amount, date ?? Today);

    private Task<Guid> AllocationAsync(LedgerDTO ledger, params FundAmount[] amounts)
        => SeedAllocationAsync(ledger.Id, "EUR", Today, amounts);
}
