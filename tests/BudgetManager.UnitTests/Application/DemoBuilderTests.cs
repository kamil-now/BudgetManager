using BudgetManager.Application.Mappers;
using BudgetManager.Application.Models;
using BudgetManager.Domain.Entities;
using Shouldly;

namespace BudgetManager.UnitTests.Application;

public class DemoBuilderTests
{
    private const string UserTitle = "Person";
    private const string BudgetName = "Home";
    private const string Main = "Main";
    private const string Euros = "Euros";
    private const string Fund = "Fund";

    private static readonly DateTimeOffset Now = new(2026, 3, 20, 10, 30, 0, TimeSpan.Zero);

    [Fact]
    public void Build_WhenMonthIsOmitted_ShouldRepeatRowEveryMonth()
    {
        // Arrange
        var preset = PresetOf(Budget(expenses: [new() { Day = 5, Title = "Bill", Amount = 10, Account = Main }]));

        // Act
        var result = Build(preset);

        // Assert
        DatesOf(result, Main, "Bill").ShouldBe([Utc(2026, 1, 5), Utc(2026, 2, 5), Utc(2026, 3, 5)]);
    }

    [Fact]
    public void Build_WhenRowIsAfterStart_ShouldLeaveItOut()
    {
        // Arrange
        var preset = PresetOf(Budget(expenses:
        [
            new() { Month = 0, Day = 20, Title = "Today", Amount = 10, Account = Main },
            new() { Month = 0, Day = 21, Title = "Tomorrow", Amount = 10, Account = Main },
        ]));

        // Act
        var result = Build(preset);

        // Assert
        DatesOf(result, Main, "Today").ShouldBe([Utc(2026, 3, 20)]);
        DatesOf(result, Main, "Tomorrow").ShouldBeEmpty();
    }

    [Fact]
    public void Build_WhenMonthIsShorterThanDay_ShouldUseItsLastDay()
    {
        // Arrange
        var preset = PresetOf(Budget(expenses: [new() { Month = -1, Day = 31, Title = "Bill", Amount = 10, Account = Main }]));

        // Act
        var result = Build(preset);

        // Assert
        DatesOf(result, Main, "Bill").ShouldBe([Utc(2026, 2, 28)]);
    }

    [Fact]
    public void Build_WhenExchangeHasFund_ShouldMoveFundToBoughtCurrency()
    {
        // Arrange
        var preset = PresetOf(Budget(
            accounts: [new() { Name = Main, Balance = 1000 }, new() { Name = Euros, Currency = "EUR", Balance = 0 }],
            exchanges: [new() { Month = 0, Day = 1, Title = "Buy euros", From = Main, Sell = 400, To = Euros, Buy = 100, Fund = Fund }]));

        // Act
        var result = Build(preset);

        // Assert
        var allocations = result.Users.Single().Allocations;
        allocations.Where(x => x.Currency == "PLN").Sum(x => x.Total).ShouldBe(600);
        allocations.Where(x => x.Currency == "EUR").Sum(x => x.Total).ShouldBe(100);
    }

    [Fact]
    public void Build_WhenAccountIsArchived_ShouldArchiveItAfterItsHistory()
    {
        // Arrange
        var preset = PresetOf(Budget(
            accounts: [new() { Name = Main, Balance = 100 }, new() { Name = "Old", Balance = 50, Archived = true }],
            expenses: [new() { Month = -1, Day = 3, Title = "Last payment", Amount = 20, Account = "Old" }]));

        // Act
        var result = Build(preset);

        // Assert
        var old = result.Users.Single().Budgets.Single().Accounts.Single(x => x.Name == "Old");
        old.IsArchived.ShouldBeTrue();
        old.Transactions.ShouldContain(x => x.Title == "Last payment");
    }

    [Fact]
    public void Build_WhenNameIsUnknown_ShouldThrowWithRowTitle()
    {
        // Arrange
        var preset = PresetOf(Budget(expenses: [new() { Month = 0, Day = 1, Title = "Broken row", Amount = 10, Account = "Missing" }]));

        // Act & Assert
        var ex = Should.Throw<InvalidOperationException>(() => Build(preset));
        ex.Message.ShouldContain(UserTitle);
        ex.Message.ShouldContain(BudgetName);
        ex.Message.ShouldContain("Broken row");
        ex.Message.ShouldContain("Missing");
    }

    [Fact]
    public void Build_WhenPositionHasPayout_ShouldLinkTheIncome_And_AllocateItToTheFund()
    {
        // Arrange
        var preset = PresetOf(Budget(positions: [Position(payouts: [new() { Month = -1, Day = 10, Title = "Dividend", Amount = 5 }])]));

        // Act
        var result = Build(preset);

        // Assert
        var user = result.Users.Single();
        var account = user.Budgets.Single().Accounts.Single();
        var payout = account.Transactions.Single(x => x.Title == "Dividend");
        payout.PositionId.ShouldBe(account.Positions.Single().Id);
        user.Allocations.Single(x => x.IncomeId == payout.Id).Total.ShouldBe(5);
    }

    [Fact]
    public void Build_WhenPositionIsClosedWithGain_ShouldAddItsResult_And_Allocation()
    {
        // Arrange
        var preset = PresetOf(Budget(positions: [Position(new() { Month = -1, Day = 20, Amount = 60 }, closed: true)]));

        // Act
        var result = Build(preset);

        // Assert
        var user = result.Users.Single();
        var account = user.Budgets.Single().Accounts.Single();
        var booked = account.Transactions.Single(x => x.Id == account.Positions.Single().ResultId);
        booked.Value.Amount.ShouldBe(10);
        user.Allocations.Single(x => x.IncomeId == booked.Id).Total.ShouldBe(10);
    }

    [Fact]
    public void Build_WhenClosingIsAfterStart_ShouldLeaveThePositionOpen()
    {
        // Arrange
        var preset = PresetOf(Budget(positions: [Position(new() { Month = 0, Day = 21, Amount = 60 }, closed: true)]));

        // Act
        var result = Build(preset);

        // Assert
        var position = result.Users.Single().Budgets.Single().Accounts.Single().Positions.Single();
        position.IsClosed.ShouldBeFalse();
        position.LastValue.ShouldBeNull();
    }

    private static DemoUsersPreset.Position Position(
        DemoUsersPreset.Valuation? value = null,
        bool closed = false,
        IEnumerable<DemoUsersPreset.Payout>? payouts = null)
        => new() { Month = -2, Day = 1, Title = "Investment", Amount = 50, Account = Main, Fund = Fund, Value = value, Closed = closed, Payouts = payouts ?? [] };

    private static DemoData Build(DemoUsersPreset preset) => DemoBuilder.Build(preset, "en", Now, Now.AddHours(24), "hash");

    private static DateTimeOffset Utc(int year, int month, int day) => new(year, month, day, 0, 0, 0, TimeSpan.Zero);

    private static DateTimeOffset[] DatesOf(DemoData result, string account, string title)
        => [.. result.Users.Single().Budgets.Single().Accounts.Single(x => x.Name == account).Transactions
            .Where(x => x.Title == title)
            .Select(x => x.Date)
            .Order()];

    private static DemoUsersPreset PresetOf(DemoUsersPreset.Budget budget) => new()
    {
        Currency = "PLN",
        FavoriteCurrencies = ["PLN"],
        DateFormat = "yyyy-MM-dd",
        Months = 3,
        Users = [new() { Title = UserTitle, Description = "Description", Budgets = [budget] }],
    };

    private static DemoUsersPreset.Budget Budget(
        IEnumerable<DemoUsersPreset.Account>? accounts = null,
        IEnumerable<DemoUsersPreset.Expense>? expenses = null,
        IEnumerable<DemoUsersPreset.Exchange>? exchanges = null,
        IEnumerable<DemoUsersPreset.Position>? positions = null)
    {
        accounts ??= [new() { Name = Main, Balance = 100 }];
        return new()
        {
            Name = BudgetName,
            Accounts = accounts,
            Funds = [new() { Name = Fund, Balance = accounts.Where(x => x.Currency is null).Sum(x => x.Balance) }],
            Expenses = expenses ?? [],
            Exchanges = exchanges ?? [],
            Positions = positions ?? [],
        };
    }
}
