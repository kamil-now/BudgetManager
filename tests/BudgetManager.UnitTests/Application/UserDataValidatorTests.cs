using BudgetManager.Application.Models;
using BudgetManager.Application.Validators;
using Shouldly;
using static BudgetManager.Application.Models.UserDataDTO;

namespace BudgetManager.UnitTests.Application;

public class UserDataValidatorTests
{
    private static readonly DateTimeOffset Date = new(2026, 5, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly StepData[] Steps = [new(2, StepType.Fixed, 900m), new(1, StepType.Percent, 10m), new(1, StepType.Remainder, null)];
    private static readonly FundAmountData[] Amounts = [new(2, 900m), new(1, 2100m)];

    private static readonly UserDataDTO Valid = new(
        new PreferencesData("dark", "dd.MM.yyyy", "EUR", ["EUR", "USD"], "en",
        [
            new DashboardData(1,
            [
                new(25, [new("accounts", 40), new("budgets", 60)]),
                new(75, [new("transactions", 100)])
            ])
        ]),
        [
            new BudgetData(
                1,
                null,
                "Home",
                [
                    new AccountData(
                        1,
                        "Bank",
                        false,
                        [new InitialBalanceData(100m, "EUR", null, Date)],
                        [new IncomeData(3000m, "EUR", Date, "Salary", Date, new IncomeAllocationData(Steps, Amounts))],
                        [new ExpenseData(45.5m, "EUR", Date, "Groceries", Date, 1)]),
                    new AccountData(2, "Dollars", false, [], [], [])
                ],
                [new FundData(1, "Food", false), new FundData(2, "Rent", false)],
                [new TransferData(1, 2, 200m, "EUR", Date, "Cash", Date)],
                [new ExchangeData(1, 2, new MoneyData(100m, "EUR"), new MoneyData(108.5m, "USD"), Date, null, Date)],
                [new InitialAllocationData("EUR", null, Date, [new(1, StepType.Fixed, 100m)], [new(1, 100m)])],
                [new AllocationData(Date, "EUR", "Move", Date, [new(1, StepType.Fixed, -50m), new(2, StepType.Fixed, 50m)], [new(1, -50m), new(2, 50m)])],
                [new AllocationTemplateData("Salary", [new(2, StepType.Fixed, 900m), new(1, StepType.Remainder, null)])],
                [new PositionData(1, 1, 1, "Bond", Date, 100m, "EUR", 110m, Date, false, 19m, Date, null, [new(Date, 5m)])])
        ]);

    public sealed class InvalidFiles : TheoryData<UserDataDTO, string>
    {
        public InvalidFiles()
        {
            const string account = "budgets[0].accounts[0]";
            const string income = $"{account}.incomes[0]";
            const string expense = $"{account}.expenses[0]";
            const string transfer = "budgets[0].transfers[0]";
            var longName = new string('a', 101);
            var longTitle = new string('a', 201);

            Add(Valid with { Preferences = Valid.Preferences with { Theme = "blue" } }, "Theme value 'blue' is not valid. Allowed values are: system, light, dark.");
            Add(WithDashboards(Valid.Preferences.Dashboards[0] with { Budget = 9 }), "preferences.dashboards[0] budget 9 does not exist in the file.");
            Add(WithDashboards(Valid.Preferences.Dashboards[0], Valid.Preferences.Dashboards[0]), "preferences.dashboards budget 1 is used more than once.");
            Add(WithDashboards(Valid.Preferences.Dashboards[0] with { Columns = [new(100, [new("investments", 100, 9)])] }), "preferences.dashboards[0] account 9 does not exist in its budget.");
            Add(WithPosition(x => x with { Account = 9 }), "budgets[0].positions[0] account 9 does not exist in the budget.");
            Add(WithPosition(x => x with { Fund = 9 }), "budgets[0].positions[0] fund 9 does not exist in the budget.");
            Add(WithPosition(x => x with { Name = "" }), "budgets[0].positions[0] name cannot be empty.");
            Add(WithPosition(x => x with { OpeningValue = 0.001m }), "budgets[0].positions[0] openingValue value '0.001' cannot have more than 2 decimal places.");
            Add(WithPosition(x => x with { TaxPercent = 12.345m }), "budgets[0].positions[0] taxPercent value '12.345' cannot have more than 2 decimal places.");
            Add(WithBudget(x => x with { Positions = [x.Positions![0], x.Positions[0]] }), "budgets[0].positions id 1 is used more than once.");
            Add(WithIncome(x => x with { Position = 9 }), $"{income} position 9 does not exist in the budget.");
            Add(WithBudgets(Valid.Budgets[0] with { Successor = 9 }), "budgets[0] successor 9 does not exist in the file.");
            Add(WithBudgets(Valid.Budgets[0] with { Id = 1 }, Valid.Budgets[0] with { Id = 1 }), "budgets id 1 is used more than once.");
            Add(WithBudgets(Valid.Budgets[0] with { Successor = 1 }), "budgets[0] successor leads back to the budget itself.");
            Add(WithBudgets(Valid.Budgets[0] with { Id = 1, Successor = 3 }, Valid.Budgets[0] with { Id = 2, Successor = 3 }, Valid.Budgets[0] with { Id = 3 }), "budgets successor 3 is used more than once.");
            Add(WithBudgets(Valid.Budgets[0] with { Id = 1, Successor = 2 }, Valid.Budgets[0] with { Id = 2, Successor = 1 }), "budgets[0] successor leads back to the budget itself.");
            Add(WithBudget(x => x with { Name = "" }), "budgets[0] name cannot be empty.");
            Add(WithBudget(x => x with { Name = longName }), "budgets[0] name value is too long. Max length is 100.");
            Add(WithAccount(x => x with { Name = "" }), $"{account} name cannot be empty.");
            Add(WithBudget(x => x with { Funds = [x.Funds[0] with { Name = "" }, x.Funds[1]] }), "budgets[0].funds[0] name cannot be empty.");
            Add(WithBudget(x => x with { Funds = [x.Funds[0] with { Name = longName }, x.Funds[1]] }), "budgets[0].funds[0] name value is too long. Max length is 100.");
            Add(WithBudget(x => x with { AllocationTemplates = [x.AllocationTemplates[0] with { Name = longName }] }), "budgets[0].allocationTemplates[0] name value is too long. Max length is 100.");
            Add(WithIncome(x => x with { Title = longTitle }), $"{income} title value is too long. Max length is 200.");
            Add(WithAccount(x => x with { InitialBalances = [x.InitialBalances[0] with { Title = longTitle }] }), $"{account}.initialBalances[0] title value is too long. Max length is 200.");
            Add(WithBudget(x => x with { Transfers = [x.Transfers[0] with { Title = longTitle }] }), $"{transfer} title value is too long. Max length is 200.");
            Add(WithBudget(x => x with { Allocations = [x.Allocations[0] with { Title = longTitle }] }), "budgets[0].allocations[0] title value is too long. Max length is 200.");
            Add(WithExpense(x => x with { Currency = "eur" }), $"{expense} currency value 'eur' is not a valid currency code.");
            Add(WithBudget(x => x with { InitialAllocations = [x.InitialAllocations[0] with { Currency = "EURO" }] }), "budgets[0].initialAllocations[0] currency value 'EURO' is not a valid currency code.");
            Add(WithBudget(x => x with { Exchanges = [x.Exchanges[0] with { Bought = new MoneyData(1m, "usd") }] }), "budgets[0].exchanges[0].bought currency value 'usd' is not a valid currency code.");
            Add(WithIncome(x => x with { Amount = 1.234m }), $"{income} amount value '1.234' cannot have more than 2 decimal places.");
            Add(WithAccount(x => x with { InitialBalances = [x.InitialBalances[0] with { Amount = 1e17m }] }), $"{account}.initialBalances[0] amount value '100000000000000000' is too large. Max absolute value is 9999999999999999.99.");
            Add(WithBudget(x => x with { Transfers = [x.Transfers[0] with { Amount = 0.001m }] }), $"{transfer} amount value '0.001' cannot have more than 2 decimal places.");
            Add(WithBudget(x => x with { Allocations = [x.Allocations[0] with { Amounts = [new(1, 0.001m)] }] }), "budgets[0].allocations[0].amounts[0] amount value '0.001' cannot have more than 2 decimal places.");
            Add(WithBudget(x => x with { AllocationTemplates = [x.AllocationTemplates[0] with { Steps = [new(2, StepType.Fixed, 1.234m)] }] }), "budgets[0].allocationTemplates[0].steps[0] amount value '1.234' cannot have more than 2 decimal places.");
            Add(WithIncome(x => x with { Amount = -1m }), $"{income} amount must be greater than zero.");
            Add(WithExpense(x => x with { Amount = 0m }), $"{expense} amount must be greater than zero.");
            Add(WithIncome(x => x with { Allocation = new IncomeAllocationData([new(1, StepType.Percent, 12.345m), new(2, StepType.Remainder, null)], Amounts) }), $"{income}.allocation.steps[0] percent value '12.345' cannot have more than 2 decimal places.");
            Add(WithBudget(x => x with { Accounts = [x.Accounts[0], x.Accounts[1] with { Id = 1 }] }), "budgets[0].accounts id 1 is used more than once.");
            Add(WithBudget(x => x with { Funds = [x.Funds[0], x.Funds[1] with { Id = 1 }] }), "budgets[0].funds id 1 is used more than once.");
            Add(WithAccount(x => x with { InitialBalances = [x.InitialBalances[0], x.InitialBalances[0]] }), $"{account}.initialBalances currency EUR is used more than once.");
            Add(WithBudget(x => x with { Transfers = [x.Transfers[0] with { From = 9 }] }), $"{transfer} from account 9 does not exist in the budget.");
            Add(WithBudget(x => x with { Exchanges = [x.Exchanges[0] with { To = 9 }] }), "budgets[0].exchanges[0] to account 9 does not exist in the budget.");
            Add(WithExpense(x => x with { Fund = 9 }), $"{expense} fund 9 does not exist in the budget.");
            Add(WithIncome(x => x with { Allocation = new IncomeAllocationData([new(9, StepType.Remainder, null)], Amounts) }), $"{income}.allocation.steps[0] fund 9 does not exist in the budget.");
            Add(WithIncome(x => x with { Allocation = new IncomeAllocationData(Steps, [new(9, 1m)]) }), $"{income}.allocation.amounts[0] fund 9 does not exist in the budget.");
            Add(WithBudget(x => x with { AllocationTemplates = [x.AllocationTemplates[0] with { Steps = [new(9, StepType.Remainder, null)] }] }), "budgets[0].allocationTemplates[0].steps[0] fund 9 does not exist in the budget.");
        }
    }

    [Fact]
    public void EnsureValid_WhenFileIsValid_ShouldNotThrow()
    {
        // Act & Assert
        Should.NotThrow(Valid.EnsureValid);
    }

    [Theory]
    [ClassData(typeof(InvalidFiles))]
    public void EnsureValid_WhenFileIsInvalid_ShouldThrowValidationExceptionWithPath(UserDataDTO data, string expectedException)
    {
        // Act & Assert
        var ex = Should.Throw<ValidationException>(data.EnsureValid);
        ex.Message.ShouldBe(expectedException);
    }

    private static UserDataDTO WithDashboards(params DashboardData[] dashboards)
        => Valid with { Preferences = Valid.Preferences with { Dashboards = dashboards } };

    private static UserDataDTO WithBudgets(params BudgetData[] budgets)
        => Valid with { Budgets = budgets };

    private static UserDataDTO WithBudget(Func<BudgetData, BudgetData> change)
        => Valid with { Budgets = [change(Valid.Budgets[0])] };

    private static UserDataDTO WithAccount(Func<AccountData, AccountData> change)
        => WithBudget(x => x with { Accounts = [change(x.Accounts[0]), .. x.Accounts.Skip(1)] });

    private static UserDataDTO WithIncome(Func<IncomeData, IncomeData> change)
        => WithAccount(x => x with { Incomes = [change(x.Incomes[0])] });

    private static UserDataDTO WithPosition(Func<PositionData, PositionData> change)
        => WithBudget(x => x with { Positions = [change(x.Positions![0])] });

    private static UserDataDTO WithExpense(Func<ExpenseData, ExpenseData> change)
        => WithAccount(x => x with { Expenses = [change(x.Expenses[0])] });
}
