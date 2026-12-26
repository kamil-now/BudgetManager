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
        new PreferencesData("dark", "dd.MM.yyyy", "EUR", ["EUR", "USD"], "en", new DashboardData(
        [
            new(25, [new("accounts", 40), new("budgets", 60)]),
            new(75, [new("transactions", 100)])
        ])),
        [
            new LedgerData(
                "Home",
                [
                    new AccountData(
                        1,
                        "Bank",
                        false,
                        new InitialBalanceData(100m, "EUR", null, Date),
                        [new IncomeData(3000m, "EUR", Date, "Salary", Date, new IncomeAllocationData(Steps, Amounts))],
                        [new ExpenseData(45.5m, "EUR", Date, "Groceries", Date, 1)]),
                    new AccountData(2, "Dollars", false, null, [], [])
                ],
                [new BudgetData("Household", [new FundData(1, "Food", false), new FundData(2, "Rent", false)])],
                [new TransferData(1, 2, 200m, "EUR", Date, "Cash", Date)],
                [new ExchangeData(1, 2, new MoneyData(100m, "EUR"), new MoneyData(108.5m, "USD"), Date, null, Date)],
                [new InitialAllocationData("EUR", null, Date, [new(1, StepType.Fixed, 100m)], [new(1, 100m)])],
                [new AllocationData(Date, "EUR", "Move", Date, [new(1, StepType.Fixed, -50m), new(2, StepType.Fixed, 50m)], [new(1, -50m), new(2, 50m)])],
                [new AllocationTemplateData("Salary", [new(2, StepType.Fixed, 900m), new(1, StepType.Remainder, null)])])
        ]);

    public sealed class InvalidFiles : TheoryData<UserDataDTO, string>
    {
        public InvalidFiles()
        {
            const string account = "ledgers[0].accounts[0]";
            const string income = $"{account}.incomes[0]";
            const string expense = $"{account}.expenses[0]";
            const string transfer = "ledgers[0].transfers[0]";
            var longName = new string('a', 101);
            var longTitle = new string('a', 201);

            Add(Valid with { Preferences = Valid.Preferences with { Theme = "blue" } }, "Theme value 'blue' is not valid. Allowed values are: system, light, dark.");
            Add(WithLedger(x => x with { Name = "" }), "ledgers[0] name cannot be empty.");
            Add(WithLedger(x => x with { Name = longName }), "ledgers[0] name value is too long. Max length is 100.");
            Add(WithAccount(x => x with { Name = "" }), $"{account} name cannot be empty.");
            Add(WithLedger(x => x with { Budgets = [x.Budgets[0] with { Name = longName }] }), "ledgers[0].budgets[0] name value is too long. Max length is 100.");
            Add(WithLedger(x => x with { Budgets = [x.Budgets[0] with { Funds = [x.Budgets[0].Funds[0] with { Name = "" }, x.Budgets[0].Funds[1]] }] }), "ledgers[0].budgets[0].funds[0] name cannot be empty.");
            Add(WithLedger(x => x with { AllocationTemplates = [x.AllocationTemplates[0] with { Name = longName }] }), "ledgers[0].allocationTemplates[0] name value is too long. Max length is 100.");
            Add(WithIncome(x => x with { Title = longTitle }), $"{income} title value is too long. Max length is 200.");
            Add(WithAccount(x => x with { InitialBalance = x.InitialBalance! with { Title = longTitle } }), $"{account}.initialBalance title value is too long. Max length is 200.");
            Add(WithLedger(x => x with { Transfers = [x.Transfers[0] with { Title = longTitle }] }), $"{transfer} title value is too long. Max length is 200.");
            Add(WithLedger(x => x with { Allocations = [x.Allocations[0] with { Title = longTitle }] }), "ledgers[0].allocations[0] title value is too long. Max length is 200.");
            Add(WithExpense(x => x with { Currency = "eur" }), $"{expense} currency value 'eur' is not a valid currency code.");
            Add(WithLedger(x => x with { InitialAllocations = [x.InitialAllocations[0] with { Currency = "EURO" }] }), "ledgers[0].initialAllocations[0] currency value 'EURO' is not a valid currency code.");
            Add(WithLedger(x => x with { Exchanges = [x.Exchanges[0] with { Bought = new MoneyData(1m, "usd") }] }), "ledgers[0].exchanges[0].bought currency value 'usd' is not a valid currency code.");
            Add(WithIncome(x => x with { Amount = 1.234m }), $"{income} amount value '1.234' cannot have more than 2 decimal places.");
            Add(WithAccount(x => x with { InitialBalance = x.InitialBalance! with { Amount = 1e17m } }), $"{account}.initialBalance amount value '100000000000000000' is too large. Max absolute value is 9999999999999999.99.");
            Add(WithLedger(x => x with { Transfers = [x.Transfers[0] with { Amount = 0.001m }] }), $"{transfer} amount value '0.001' cannot have more than 2 decimal places.");
            Add(WithLedger(x => x with { Allocations = [x.Allocations[0] with { Amounts = [new(1, 0.001m)] }] }), "ledgers[0].allocations[0].amounts[0] amount value '0.001' cannot have more than 2 decimal places.");
            Add(WithLedger(x => x with { AllocationTemplates = [x.AllocationTemplates[0] with { Steps = [new(2, StepType.Fixed, 1.234m)] }] }), "ledgers[0].allocationTemplates[0].steps[0] amount value '1.234' cannot have more than 2 decimal places.");
            Add(WithIncome(x => x with { Amount = -1m }), $"{income} amount must be greater than zero.");
            Add(WithExpense(x => x with { Amount = 0m }), $"{expense} amount must be greater than zero.");
            Add(WithIncome(x => x with { Allocation = new IncomeAllocationData([new(1, StepType.Percent, 12.345m), new(2, StepType.Remainder, null)], Amounts) }), $"{income}.allocation.steps[0] percent value '12.345' cannot have more than 2 decimal places.");
            Add(WithLedger(x => x with { Accounts = [x.Accounts[0], x.Accounts[1] with { Id = 1 }] }), "ledgers[0].accounts id 1 is used more than once.");
            Add(WithLedger(x => x with { Budgets = [x.Budgets[0] with { Funds = [x.Budgets[0].Funds[0], x.Budgets[0].Funds[1] with { Id = 1 }] }] }), "ledgers[0].budgets funds id 1 is used more than once.");
            Add(WithLedger(x => x with { Transfers = [x.Transfers[0] with { From = 9 }] }), $"{transfer} from account 9 does not exist in the ledger.");
            Add(WithLedger(x => x with { Exchanges = [x.Exchanges[0] with { To = 9 }] }), "ledgers[0].exchanges[0] to account 9 does not exist in the ledger.");
            Add(WithExpense(x => x with { Fund = 9 }), $"{expense} fund 9 does not exist in the ledger.");
            Add(WithIncome(x => x with { Allocation = new IncomeAllocationData([new(9, StepType.Remainder, null)], Amounts) }), $"{income}.allocation.steps[0] fund 9 does not exist in the ledger.");
            Add(WithIncome(x => x with { Allocation = new IncomeAllocationData(Steps, [new(9, 1m)]) }), $"{income}.allocation.amounts[0] fund 9 does not exist in the ledger.");
            Add(WithLedger(x => x with { AllocationTemplates = [x.AllocationTemplates[0] with { Steps = [new(9, StepType.Remainder, null)] }] }), "ledgers[0].allocationTemplates[0].steps[0] fund 9 does not exist in the ledger.");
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

    private static UserDataDTO WithLedger(Func<LedgerData, LedgerData> change)
        => Valid with { Ledgers = [change(Valid.Ledgers[0])] };

    private static UserDataDTO WithAccount(Func<AccountData, AccountData> change)
        => WithLedger(x => x with { Accounts = [change(x.Accounts[0]), .. x.Accounts.Skip(1)] });

    private static UserDataDTO WithIncome(Func<IncomeData, IncomeData> change)
        => WithAccount(x => x with { Incomes = [change(x.Incomes[0])] });

    private static UserDataDTO WithExpense(Func<ExpenseData, ExpenseData> change)
        => WithAccount(x => x with { Expenses = [change(x.Expenses[0])] });
}
