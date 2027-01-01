using BudgetManager.Application.Commands;
using BudgetManager.Application.Models;
using BudgetManager.Application.Queries;
using BudgetManager.Application.Validators;
using BudgetManager.Domain.Enums;
using BudgetManager.Domain.Models;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class GetBudgetFeedTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private static readonly DateTimeOffset Today = new(2026, 6, 15, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task GetBudgetFeed_WhenBudgetHasEveryKindOfItem_ShouldReturnOneItemOfEachTypeNewestFirst()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");
        var cash = budget.Accounts.Single().Id;
        var card = await Mediator.Send(new CreateAccountCommand(budget.Id, new(0, "EUR"), "Card"));
        var income = await IncomeAsync(cash, FundId(budget, "Food"), 100, Today.AddDays(-5));
        var expense = await ExpenseAsync(cash, FundId(budget, "Food"), 40, Today.AddDays(-4));
        var transfer = await Mediator.Send(new CreateAccountTransferCommand(cash, card, new(10, "EUR"), Today.AddDays(-3), "Move"));
        var exchange = await Mediator.Send(new CreateCurrencyExchangeCommand(cash, null, new(11, "USD"), new(10, "EUR"), Today.AddDays(-2), "Exchange"));
        var allocation = await SeedAllocationAsync(budget.Id, "EUR", Today.AddDays(-1), new FundAmount(FundId(budget, "Food"), 20));

        // Act
        var result = await Mediator.Send(new GetBudgetFeedQuery(budget.Id, new()));

        // Assert
        result.Items.Select(x => (x.Id, x.Type)).ShouldBe([
            (allocation, FeedItemType.Allocation),
            (exchange, FeedItemType.Exchange),
            (transfer, FeedItemType.Transfer),
            (expense, FeedItemType.Expense),
            (income, FeedItemType.Income)]);
    }

    [Fact]
    public async Task GetBudgetFeed_WhenTypesAreSet_ShouldReturnOnlyItemsOfThoseTypes()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");
        var cash = budget.Accounts.Single().Id;
        var income = await IncomeAsync(cash, FundId(budget, "Food"), 100);
        await ExpenseAsync(cash, FundId(budget, "Food"), 40);
        var allocation = await AllocationAsync(budget, new FundAmount(FundId(budget, "Food"), 20));

        // Act
        var result = await Mediator.Send(new GetBudgetFeedQuery(budget.Id, new() { Types = [FeedItemType.Income, FeedItemType.Allocation] }));

        // Assert
        result.Items.Select(x => x.Id).ShouldBe([allocation, income], ignoreOrder: true);
    }

    [Theory]
    [InlineData("groceries")]
    [InlineData("GROCER")]
    [InlineData("cash")]
    public async Task GetBudgetFeed_WhenSearchMatchesTitleOrAccount_ShouldReturnMatchingItemsIgnoringCase(string search)
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");
        var cash = budget.Accounts.Single().Id;
        var card = await Mediator.Send(new CreateAccountCommand(budget.Id, new(0, "EUR"), "Card"));
        var groceries = await Mediator.Send(new CreateExpenseCommand(new(-30, "EUR"), cash, FundId(budget, "Food"), Today, "Groceries"));
        await Mediator.Send(new CreateExpenseCommand(new(-10, "EUR"), card, FundId(budget, "Food"), Today, "Bus"));

        // Act
        var result = await Mediator.Send(new GetBudgetFeedQuery(budget.Id, new() { Search = search }));

        // Assert
        result.Items.ShouldHaveSingleItem().Id.ShouldBe(groceries);
    }

    [Fact]
    public async Task GetBudgetFeed_WhenSearchMatchesFundName_ShouldReturnItsAllocations()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food", "Rent");
        var rent = await AllocationAsync(budget, new FundAmount(FundId(budget, "Rent"), 20));
        await AllocationAsync(budget, new FundAmount(FundId(budget, "Food"), 20));

        // Act
        var result = await Mediator.Send(new GetBudgetFeedQuery(budget.Id, new() { Search = "ren" }));

        // Assert
        result.Items.ShouldHaveSingleItem().Id.ShouldBe(rent);
    }

    [Fact]
    public async Task GetBudgetFeed_WhenSearchHasLikeWildcards_ShouldMatchThemLiterally()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();
        var cash = budget.Accounts.Single().Id;
        var discount = await Mediator.Send(new CreateExpenseCommand(new(-30, "EUR"), cash, FundId(budget, "Food"), Today, "50% off"));
        await Mediator.Send(new CreateExpenseCommand(new(-10, "EUR"), cash, FundId(budget, "Food"), Today, "50 off"));

        // Act
        var result = await Mediator.Send(new GetBudgetFeedQuery(budget.Id, new() { Search = "0%" }));

        // Assert
        result.Items.ShouldHaveSingleItem().Id.ShouldBe(discount);
    }

    [Fact]
    public async Task GetBudgetFeed_WhenAccountIdIsSet_ShouldReturnOnlyAccountItemsTouchingIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");
        var cash = budget.Accounts.Single().Id;
        var card = await Mediator.Send(new CreateAccountCommand(budget.Id, new(0, "EUR"), "Card"));
        var savings = await SeedAccountAsync(budget.Id);
        await IncomeAsync(cash, FundId(budget, "Food"), 100);
        var cardIncome = await IncomeAsync(card, FundId(budget, "Food"), 50);
        var intoCard = await Mediator.Send(new CreateAccountTransferCommand(cash, card, new(10, "EUR"), Today, "Into card"));
        var outOfCard = await Mediator.Send(new CreateAccountTransferCommand(card, savings, new(5, "EUR"), Today, "Out of card"));
        await Mediator.Send(new CreateAccountTransferCommand(cash, savings, new(5, "EUR"), Today, "Elsewhere"));
        await AllocationAsync(budget, new FundAmount(FundId(budget, "Food"), 20));

        // Act
        var result = await Mediator.Send(new GetBudgetFeedQuery(budget.Id, new() { AccountId = card }));

        // Assert
        result.Items.Select(x => x.Id).ShouldBe([cardIncome, intoCard, outOfCard], ignoreOrder: true);
    }

    [Fact]
    public async Task GetBudgetFeed_WhenFundIdIsSet_ShouldReturnItsFundItemsAndIncomesAllocatedIntoIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food", "Rent");
        var cash = budget.Accounts.Single().Id;
        var allocatedToFood = await IncomeAsync(cash, FundId(budget, "Food"), 100);
        var food = await AllocationAsync(budget, new FundAmount(FundId(budget, "Food"), 20));
        await AllocationAsync(budget, new FundAmount(FundId(budget, "Rent"), 20));

        // Act
        var result = await Mediator.Send(new GetBudgetFeedQuery(budget.Id, new() { FundId = FundId(budget, "Food") }));

        // Assert
        result.Items.Select(x => x.Id).ShouldBe([allocatedToFood, food], ignoreOrder: true);
    }

    [Fact]
    public async Task GetBudgetFeed_WhenIncomeIsAllocated_ShouldNestItsAllocationsInsteadOfListingThem()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food", "Rent");
        var cash = budget.Accounts.Single().Id;
        var income = await SeedIncomeAsync(cash, Today, new(FundId(budget, "Food"), 50), new(FundId(budget, "Rent"), 50));

        // Act
        var result = await Mediator.Send(new GetBudgetFeedQuery(budget.Id, new()));

        // Assert
        var item = result.Items.ShouldHaveSingleItem();
        item.ShouldSatisfyAllConditions(
            x => x.Id.ShouldBe(income),
            x => x.Allocated.ShouldBe(100),
            x => x.FundTransactions.Select(a => (a.FundName, a.Value)).ShouldBe([
                ("Food", new Money(50, "EUR")),
                ("Rent", new Money(50, "EUR"))], ignoreOrder: true));
    }

    [Fact]
    public async Task GetBudgetFeed_WhenExpenseIsPaidFromFund_ShouldCarryTheFund()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");
        var expense = await ExpenseAsync(budget.Accounts.Single().Id, FundId(budget, "Food"), 30);

        // Act
        var result = await Mediator.Send(new GetBudgetFeedQuery(budget.Id, new()));

        // Assert
        var item = result.Items.ShouldHaveSingleItem();
        item.ShouldSatisfyAllConditions(
            x => x.Id.ShouldBe(expense),
            x => x.Type.ShouldBe(FeedItemType.Expense),
            x => x.FundId.ShouldBe(FundId(budget, "Food")),
            x => x.FundName.ShouldBe("Food"),
            x => x.Allocated.ShouldBe(0),
            x => x.FundTransactions.ShouldBeEmpty());
    }

    [Fact]
    public async Task GetBudgetFeed_WhenFundIdIsSet_ShouldReturnExpensesPaidFromIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food", "Rent");
        var cash = budget.Accounts.Single().Id;
        var paidFromFood = await ExpenseAsync(cash, FundId(budget, "Food"), 30);
        await ExpenseAsync(cash, FundId(budget, "Rent"), 40);

        // Act
        var result = await Mediator.Send(new GetBudgetFeedQuery(budget.Id, new() { FundId = FundId(budget, "Food") }));

        // Assert
        result.Items.ShouldHaveSingleItem().Id.ShouldBe(paidFromFood);
    }

    [Fact]
    public async Task GetBudgetFeed_WhenSearchMatchesFundNameOfPaidExpense_ShouldReturnIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food", "Rent");
        var cash = budget.Accounts.Single().Id;
        var paid = await ExpenseAsync(cash, FundId(budget, "Rent"), 30);
        await ExpenseAsync(cash, FundId(budget, "Food"), 40);

        // Act
        var result = await Mediator.Send(new GetBudgetFeedQuery(budget.Id, new() { Search = "ren" }));

        // Assert
        result.Items.ShouldHaveSingleItem().Id.ShouldBe(paid);
    }

    [Fact]
    public async Task GetBudgetFeed_WhenAllocationHasSeveralFunds_ShouldReturnOneItemWithTheLines()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food", "Rent");
        var allocation = await AllocationAsync(budget, new(FundId(budget, "Food"), 20), new(FundId(budget, "Rent"), 30));

        // Act
        var result = await Mediator.Send(new GetBudgetFeedQuery(budget.Id, new()));

        // Assert
        var item = result.Items.ShouldHaveSingleItem();
        item.ShouldSatisfyAllConditions(
            x => x.Id.ShouldBe(allocation),
            x => x.Type.ShouldBe(FeedItemType.Allocation),
            x => x.Value.ShouldBe(new Money(50, "EUR")),
            x => x.FundName.ShouldBe("Food, Rent"),
            x => x.IsInitial.ShouldBeFalse(),
            x => x.FundTransactions.Select(a => (a.FundName, a.Value)).ShouldBe([
                ("Food", new Money(20, "EUR")),
                ("Rent", new Money(30, "EUR"))], ignoreOrder: true));
    }

    [Fact]
    public async Task GetBudgetFeed_WhenAllocationMovesMoneyBetweenFunds_ShouldReturnItWithItsNegativeLine()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food", "Rent");
        var move = await AllocationAsync(budget, new(FundId(budget, "Food"), -20), new(FundId(budget, "Rent"), 20));

        // Act
        var result = await Mediator.Send(new GetBudgetFeedQuery(budget.Id, new()));

        // Assert
        result.Items.ShouldHaveSingleItem().ShouldSatisfyAllConditions(
            x => x.Id.ShouldBe(move),
            x => x.Value.ShouldBe(new Money(0, "EUR")),
            x => x.FundTransactions.Select(a => (a.FundName, a.Value)).ShouldBe([
                ("Food", new Money(-20, "EUR")),
                ("Rent", new Money(20, "EUR"))], ignoreOrder: true));
    }

    [Fact]
    public async Task GetBudgetFeed_WhenAllocationHasTitle_ShouldReturnIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");
        await Mediator.Send(new CreateAllocationCommand(budget.Id, 10, "EUR", [new(FundId(budget, "Food"), 0, AllocationStepType.Remainder)], Today, "initial"));

        // Act
        var result = await Mediator.Send(new GetBudgetFeedQuery(budget.Id, new() { Types = [FeedItemType.Allocation] }));

        // Assert
        result.Items.ShouldHaveSingleItem().Title.ShouldBe("initial");
    }

    [Fact]
    public async Task GetBudgetFeed_WhenTypesAreAllocation_ShouldNotListAllocationsOfIncomes()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");
        await IncomeAsync(budget.Accounts.Single().Id, FundId(budget, "Food"), 100);

        // Act
        var result = await Mediator.Send(new GetBudgetFeedQuery(budget.Id, new() { Types = [FeedItemType.Allocation] }));

        // Assert
        result.Items.ShouldBeEmpty();
    }

    [Fact]
    public async Task GetBudgetFeed_WhenFundIsArchived_ShouldStillReturnItsRows()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");
        var allocation = await AllocationAsync(budget, new FundAmount(FundId(budget, "Food"), 10));
        await ArchiveFundAsync(budget, "Food");

        // Act
        var result = await Mediator.Send(new GetBudgetFeedQuery(budget.Id, new()));

        // Assert
        result.Items.ShouldHaveSingleItem().Id.ShouldBe(allocation);
    }

    [Fact]
    public async Task GetBudgetFeed_WhenFundIdIsSet_ShouldReturnAllocationsWithALineInIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food", "Rent", "Fun");
        var both = await AllocationAsync(budget, new(FundId(budget, "Food"), 20), new(FundId(budget, "Rent"), 30));
        await AllocationAsync(budget, new FundAmount(FundId(budget, "Fun"), 10));

        // Act
        var result = await Mediator.Send(new GetBudgetFeedQuery(budget.Id, new() { FundId = FundId(budget, "Rent") }));

        // Assert
        var item = result.Items.ShouldHaveSingleItem();
        item.Id.ShouldBe(both);
        item.FundTransactions.Count().ShouldBe(2);
    }

    [Fact]
    public async Task GetBudgetFeed_WhenBudgetHasInitialAllocation_ShouldReturnItMarkedAsOpeningRow()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budgetId = await Mediator.Send(new CreateBudgetCommand(
            $"Budget {Guid.NewGuid()}",
            [new CreateFundDTO("Food"), new CreateFundDTO("Rent")],
            [new CreateAccountDTO(new(100, "EUR"), "Cash")],
            [new InitialFundAmountDTO("Food", new(60, "EUR")), new InitialFundAmountDTO("Rent", new(40, "EUR"))]));

        // Act
        var result = await Mediator.Send(new GetBudgetFeedQuery(budgetId, new() { Types = [FeedItemType.Allocation] }));

        // Assert
        result.Items.ShouldHaveSingleItem().ShouldSatisfyAllConditions(
            x => x.IsInitial.ShouldBeTrue(),
            x => x.Value.ShouldBe(new Money(100, "EUR")),
            x => x.FundTransactions.Count().ShouldBe(2));
    }

    [Fact]
    public async Task GetBudgetFeed_WhenMoneyIsTransferred_ShouldReturnTransferFromSourceToTarget()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();
        var cash = budget.Accounts.Single().Id;
        var card = await Mediator.Send(new CreateAccountCommand(budget.Id, new(0, "EUR"), "Card"));
        var transfer = await Mediator.Send(new CreateAccountTransferCommand(cash, card, new(50, "EUR"), Today, "Move"));

        // Act
        var result = await Mediator.Send(new GetBudgetFeedQuery(budget.Id, new()));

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
    public async Task GetBudgetFeed_WhenCurrencyIsExchanged_ShouldReturnExchangeWithSentAndReceived()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();
        var cash = budget.Accounts.Single().Id;
        var exchange = await Mediator.Send(new CreateCurrencyExchangeCommand(cash, null, new(110, "USD"), new(100, "EUR"), Today, "Exchange"));

        // Act
        var result = await Mediator.Send(new GetBudgetFeedQuery(budget.Id, new()));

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
    public async Task GetBudgetFeed_WhenTransactionIsInitial_ShouldReturnItAsMarkedIncome()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();
        await Mediator.Send(new CreateAccountCommand(budget.Id, new(50, "EUR"), "Card"));

        // Act
        var result = await Mediator.Send(new GetBudgetFeedQuery(budget.Id, new()));

        // Assert
        result.Items.ShouldHaveSingleItem().ShouldSatisfyAllConditions(
            x => x.Type.ShouldBe(FeedItemType.Income),
            x => x.IsInitial.ShouldBeTrue(),
            x => x.Value.ShouldBe(new Money(50, "EUR")));
    }

    [Fact]
    public async Task GetBudgetFeed_WhenFromAndToAreSet_ShouldReturnOnlyItemsInRange()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();
        var cash = budget.Accounts.Single().Id;
        await IncomeAsync(cash, FundId(budget, "Food"), 10, Today.AddDays(-10));
        var inRange = await IncomeAsync(cash, FundId(budget, "Food"), 20, Today);
        await IncomeAsync(cash, FundId(budget, "Food"), 30, Today.AddDays(10));

        // Act
        var result = await Mediator.Send(new GetBudgetFeedQuery(budget.Id, new() { From = Today.AddDays(-1), To = Today.AddDays(1) }));

        // Assert
        result.Items.ShouldHaveSingleItem().Id.ShouldBe(inRange);
    }

    [Fact]
    public async Task GetBudgetFeed_WhenOffsetAndLimitAreSet_ShouldReturnThatPageWithTheTotal()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();
        var cash = budget.Accounts.Single().Id;
        var ids = new List<Guid>();
        for (var day = 0; day < 5; day++)
        {
            ids.Add(await IncomeAsync(cash, FundId(budget, "Food"), 10 + day, Today.AddDays(-day)));
        }

        // Act
        var result = await Mediator.Send(new GetBudgetFeedQuery(budget.Id, new() { Offset = 1, Limit = 2 }));

        // Assert
        result.ShouldSatisfyAllConditions(
            x => x.Items.Select(i => i.Id).ShouldBe([ids[1], ids[2]]),
            x => x.Total.ShouldBe(5),
            x => x.Offset.ShouldBe(1),
            x => x.Limit.ShouldBe(2));
    }

    [Fact]
    public async Task GetBudgetFeed_WhenItemsShareTheirDate_ShouldPageThemInAStableOrder()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync("Food");
        var cash = budget.Accounts.Single().Id;
        for (var i = 0; i < 4; i++)
        {
            await IncomeAsync(cash, FundId(budget, "Food"), 10 + i);
            await AllocationAsync(budget, new FundAmount(FundId(budget, "Food"), 1 + i));
        }
        var all = await Mediator.Send(new GetBudgetFeedQuery(budget.Id, new()));

        // Act
        var pages = new List<Guid>();
        for (var offset = 0; offset < all.Total; offset += 3)
        {
            var page = await Mediator.Send(new GetBudgetFeedQuery(budget.Id, new() { Offset = offset, Limit = 3 }));
            pages.AddRange(page.Items.Select(x => x.Id));
        }

        // Assert
        pages.ShouldBe(all.Items.Select(x => x.Id));
    }

    [Fact]
    public async Task GetBudgetFeed_WhenFromIsLaterThanTo_ShouldThrowValidationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();

        // Act & Assert
        await Should.ThrowAsync<ValidationException>(() =>
            Mediator.Send(new GetBudgetFeedQuery(budget.Id, new() { From = Today, To = Today.AddDays(-1) })));
    }

    public sealed class InvalidFilters : TheoryData<BudgetFeedFiltersDTO, string>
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
    public async Task GetBudgetFeed_WhenFiltersAreInvalid_ShouldThrowValidationException(BudgetFeedFiltersDTO filters, string expectedError)
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();

        // Act & Assert
        var ex = await Should.ThrowAsync<ValidationException>(() => Mediator.Send(new GetBudgetFeedQuery(budget.Id, filters)));
        ex.Message.ShouldBe(expectedError);
    }

    [Fact]
    public async Task GetBudgetFeed_WhenBudgetBelongsToAnotherUser_ShouldThrowAuthorizationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();

        await MockAuthenticatedUserAsync();

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() => Mediator.Send(new GetBudgetFeedQuery(budget.Id, new())));
    }

    private Task<Guid> IncomeAsync(Guid accountId, Guid fundId, decimal amount, DateTimeOffset? date = null)
        => SeedIncomeAsync(accountId, date ?? Today, new FundAmount(fundId, amount));

    private Task<Guid> ExpenseAsync(Guid accountId, Guid fundId, decimal amount, DateTimeOffset? date = null)
        => SeedExpenseAsync(accountId, fundId, amount, date ?? Today);

    private Task<Guid> AllocationAsync(BudgetDTO budget, params FundAmount[] amounts)
        => SeedAllocationAsync(budget.Id, "EUR", Today, amounts);

    [Fact]
    public async Task GetBudgetFeed_WhenTransactionIsBookedByAPosition_ShouldReturnItsPositionId()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (budget, positionId) = await SeedBudgetWithPositionAsync();
        await ClosePositionAsync(positionId, 130);

        // Act
        var result = await Mediator.Send(new GetBudgetFeedQuery(budget.Id, new() { Types = [FeedItemType.Income] }));

        // Assert
        result.Items.Where(x => x.PositionId is not null).ShouldHaveSingleItem().PositionId.ShouldBe(positionId);
    }
}
