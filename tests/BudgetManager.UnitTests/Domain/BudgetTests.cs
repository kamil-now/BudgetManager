using BudgetManager.Application.Models;
using BudgetManager.Domain;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Enums;
using BudgetManager.Domain.Models;
using Shouldly;

namespace BudgetManager.UnitTests.Domain;

public class BudgetTests
{
    private static readonly string[] FundNames = ["Food", "Rent"];

    [Fact]
    public void Create_WhenAccountNamesAreNotUnique_ShouldThrowDomainException()
    {
        // Act & Assert
        var ex = Should.Throw<DomainException>(() =>
            Budget.Create(Guid.NewGuid(), "Budget", [("Cash", new Money(1, "EUR")), ("Cash", new Money(2, "EUR"))], FundNames));
        ex.Message.ShouldBe("Account with name Cash already exists in the budget.");
    }

    [Fact]
    public void Create_WhenFundNamesAreNotUnique_ShouldThrowDomainException()
    {
        // Act & Assert
        var ex = Should.Throw<DomainException>(() => Budget.Create(Guid.NewGuid(), "Budget", [], ["Food", "Food"]));
        ex.Message.ShouldBe("Fund with name Food already exists in the budget.");
    }

    public sealed class InvalidInitialBalanceAllocations : TheoryData<Money[], (string, Money)[], string>
    {
        public InvalidInitialBalanceAllocations()
        {
            const string name = "Initial allocation to Food";
            Money[] eur100 = [new(100, "EUR")];

            Add(eur100, [], "Initial allocations in EUR must add up to 100 (got 0).");
            Add(eur100, [("Food", new(0, "EUR"))], $"{name} amount must be positive.");
            Add(eur100, [("Food", new(-1, "EUR"))], $"{name} amount must be positive.");
            Add(eur100, [("Missing", new(100, "EUR"))], "Initial allocation to Missing does not match any fund of the budget.");
            Add(eur100, [("Food", new(50, "EUR")), ("Food", new(50, "EUR"))], "Initial allocations must have unique funds per currency.");
            Add(eur100, [("Food", new(100, "EUR")), ("Food", new(10, "USD"))], "Nothing to allocate in USD.");
            Add([new(0, "EUR")], [("Food", new(10, "EUR"))], "Nothing to allocate in EUR.");
            Add([new(-100, "EUR")], [("Food", new(10, "EUR"))], "Nothing to allocate in EUR.");
            Add(eur100, [("Food", new(60, "EUR"))], "Initial allocations in EUR must add up to 100 (got 60).");
            Add(eur100, [("Food", new(60, "EUR")), ("Rent", new(50, "EUR"))], "Initial allocations in EUR must add up to 100 (got 110).");
            Add([new(100, "EUR"), new(50, "USD")], [("Food", new(100, "EUR"))], "Initial allocations in USD must add up to 50 (got 0).");
        }
    }

    [Theory]
    [ClassData(typeof(InvalidInitialBalanceAllocations))]
    public void AllocateInitialBalances_WhenAllocationsAreInvalid_ShouldThrowDomainException(Money[] balances, (string, Money)[] allocations, string expectedException)
    {
        // Arrange
        var budget = NewBudget(balances);

        // Act & Assert
        var ex = Should.Throw<DomainException>(() => budget.AllocateInitialBalances(allocations));
        ex.Message.ShouldBe(expectedException);
    }

    public sealed class ValidInitialBalanceAllocations : TheoryData<Money[], (string, Money)[]>
    {
        public ValidInitialBalanceAllocations()
        {
            Add([new(0, "EUR")], []);
            Add([new(-100, "EUR")], []);
            Add([new(100, "EUR")], [("Food", new(100, "EUR"))]);
            Add([new(100, "EUR")], [("Food", new(60, "EUR")), ("Rent", new(40, "EUR"))]);
            Add([new(100, "EUR"), new(-40, "EUR")], [("Food", new(60, "EUR"))]);
            Add([new(100, "EUR"), new(50, "USD")], [("Food", new(100, "EUR")), ("Food", new(50, "USD"))]);
        }
    }

    [Theory]
    [ClassData(typeof(ValidInitialBalanceAllocations))]
    public void AllocateInitialBalances_WhenAllocationsAreValid_ShouldCreateAnAllocationPerCurrency(Money[] balances, (string, Money Value)[] allocations)
    {
        // Arrange
        var budget = NewBudget(balances);

        // Act
        var result = budget.AllocateInitialBalances(allocations);

        // Assert
        result.Select(x => new Money(x.Total, x.Currency)).ShouldBe(
            allocations.GroupBy(x => x.Value.Currency).Select(x => new Money(x.Sum(a => a.Value.Amount), x.Key)));
    }

    [Fact]
    public void UpdateAccount_WhenAccountStaysArchived_And_NameChanges_ShouldThrowDomainException()
    {
        // Arrange
        var budget = NewBudget([new(100, "EUR")]);
        var account = budget.Accounts.Single();
        budget.UpdateAccount(account, account.Name, isArchived: true);

        // Act & Assert
        var ex = Should.Throw<DomainException>(() => budget.UpdateAccount(account, "Renamed", isArchived: true));
        ex.Message.ShouldBe("This operation is not allowed on an archived account.");
    }

    [Fact]
    public void UpdateAccount_WhenAccountStaysArchived_And_NameIsTheSame_ShouldKeepIt()
    {
        // Arrange
        var budget = NewBudget([new(100, "EUR")]);
        var account = budget.Accounts.Single();
        budget.UpdateAccount(account, account.Name, isArchived: true);

        // Act
        budget.UpdateAccount(account, account.Name, isArchived: true);

        // Assert
        account.IsArchived.ShouldBeTrue();
    }

    [Fact]
    public void UpdateAccount_WhenArchivedAccountIsRestored_And_NameChanges_ShouldRestoreIt_And_RenameIt()
    {
        // Arrange
        var budget = NewBudget([new(100, "EUR")]);
        var account = budget.Accounts.Single();
        budget.UpdateAccount(account, account.Name, isArchived: true);

        // Act
        budget.UpdateAccount(account, "Renamed", isArchived: false);

        // Assert
        account.ShouldSatisfyAllConditions(
            x => x.IsArchived.ShouldBeFalse(),
            x => x.Name.ShouldBe("Renamed"));
    }

    [Fact]
    public void Restore_WhenAccountIsGiven_ShouldAddItWithoutTransactions()
    {
        // Act
        var budget = Budget.Restore(Guid.NewGuid(), "Budget", ["Cash"], FundNames);

        // Assert
        budget.Accounts.Single().ShouldSatisfyAllConditions(
            x => x.Name.ShouldBe("Cash"),
            x => x.Transactions.ShouldBeEmpty());
    }

    [Fact]
    public void Restore_WhenItemsAreGiven_ShouldKeepTheirOrder()
    {
        // Act
        var budget = Budget.Restore(Guid.NewGuid(), "Budget", ["Wallet", "Bank", "Cash"], FundNames);

        // Assert
        budget.ShouldSatisfyAllConditions(
            x => x.Accounts.Select(a => (a.Name, a.Sequence)).ShouldBe([("Wallet", 0), ("Bank", 1), ("Cash", 2)]),
            x => x.Funds.Select(f => (f.Name, f.Sequence)).ShouldBe([("Food", 0), ("Rent", 1)]));
    }

    [Fact]
    public void RestoreArchived_WhenArchivedAccountsShareName_ShouldArchiveThem()
    {
        // Arrange
        var budget = Budget.Restore(Guid.NewGuid(), "Budget", ["Cash", "Cash"], FundNames);

        // Act
        budget.RestoreArchived(budget.Accounts.Select(x => x.Id).ToHashSet(), new HashSet<Guid>());

        // Assert
        budget.Accounts.ShouldAllBe(x => x.IsArchived);
    }

    [Fact]
    public void RestoreArchived_WhenActiveAccountsShareName_ShouldThrowDomainException()
    {
        // Arrange
        var budget = Budget.Restore(Guid.NewGuid(), "Budget", ["Cash", "Cash"], FundNames);

        // Act & Assert
        var ex = Should.Throw<DomainException>(() => budget.RestoreArchived(new HashSet<Guid>(), new HashSet<Guid>()));
        ex.Message.ShouldBe("Account with name Cash already exists in the budget.");
    }

    [Fact]
    public void RestoreArchived_WhenActiveFundsShareName_ShouldThrowDomainException()
    {
        // Arrange
        var budget = Budget.Restore(Guid.NewGuid(), "Budget", [], ["Food", "Food"]);

        // Act & Assert
        var ex = Should.Throw<DomainException>(() => budget.RestoreArchived(new HashSet<Guid>(), new HashSet<Guid>()));
        ex.Message.ShouldBe("Fund with name Food already exists in the budget.");
    }

    [Fact]
    public void AddFund_WhenNameIsTaken_ShouldThrowDomainException()
    {
        // Arrange
        var budget = NewBudget([]);

        // Act & Assert
        var ex = Should.Throw<DomainException>(() => budget.AddFund("Food"));
        ex.Message.ShouldBe("Fund with name Food already exists in the budget.");
    }

    [Fact]
    public void AddFund_WhenFundsExist_ShouldPutItFirst()
    {
        // Arrange
        var budget = NewBudget([]);

        // Act
        var fund = budget.AddFund("Travel");

        // Assert
        budget.Funds.OrderBy(x => x.Sequence).First().ShouldBe(fund);
    }

    [Fact]
    public void UpdateFund_WhenFundIsArchived_ShouldPutItLast()
    {
        // Arrange
        var budget = NewBudget([]);
        var food = budget.Funds.Single(x => x.Name == "Food");

        // Act
        budget.UpdateFund(food, "Food", isArchived: true);

        // Assert
        budget.Funds.OrderBy(x => x.Sequence).Last().ShouldBe(food);
    }

    [Fact]
    public void UpdateFund_WhenFundIsArchived_ShouldPutItAfterFundsArchivedBefore()
    {
        // Arrange
        var budget = NewBudget([]);
        var food = budget.Funds.Single(x => x.Name == "Food");
        var rent = budget.Funds.Single(x => x.Name == "Rent");
        budget.UpdateFund(rent, "Rent", isArchived: true);

        // Act
        budget.UpdateFund(food, "Food", isArchived: true);

        // Assert
        budget.Funds.OrderBy(x => x.Sequence).ShouldBe([rent, food]);
    }

    [Fact]
    public void UpdateFund_WhenFundStaysArchived_And_NameIsTheSame_ShouldKeepIt()
    {
        // Arrange
        var budget = NewBudget([]);
        var food = budget.Funds.Single(x => x.Name == "Food");
        budget.UpdateFund(food, "Food", isArchived: true);
        var sequence = food.Sequence;

        // Act
        budget.UpdateFund(food, "Food", isArchived: true);

        // Assert
        food.ShouldSatisfyAllConditions(
            x => x.IsArchived.ShouldBeTrue(),
            x => x.Sequence.ShouldBe(sequence));
    }

    [Fact]
    public void UpdateFund_WhenArchivedFundIsRestored_ShouldPutItFirst()
    {
        // Arrange
        var budget = NewBudget([]);
        var rent = budget.Funds.Single(x => x.Name == "Rent");
        budget.UpdateFund(rent, "Rent", isArchived: true);

        // Act
        budget.UpdateFund(rent, "Rent", isArchived: false);

        // Assert
        budget.Funds.OrderBy(x => x.Sequence).First().ShouldBe(rent);
    }

    [Fact]
    public void UpdateFund_WhenFundStaysArchived_And_NameChanges_ShouldThrowDomainException()
    {
        // Arrange
        var budget = NewBudget([]);
        var food = budget.Funds.Single(x => x.Name == "Food");
        budget.UpdateFund(food, "Food", isArchived: true);

        // Act & Assert
        var ex = Should.Throw<DomainException>(() => budget.UpdateFund(food, "Groceries", isArchived: true));
        ex.Message.ShouldBe("This operation is not allowed on an archived fund.");
    }

    [Fact]
    public void UpdateFund_WhenArchivedFundIsRestored_And_NameChanges_ShouldRestoreIt_And_RenameIt()
    {
        // Arrange
        var budget = NewBudget([]);
        var food = budget.Funds.Single(x => x.Name == "Food");
        budget.UpdateFund(food, "Food", isArchived: true);

        // Act
        budget.UpdateFund(food, "Groceries", isArchived: false);

        // Assert
        food.ShouldSatisfyAllConditions(
            x => x.IsArchived.ShouldBeFalse(),
            x => x.Name.ShouldBe("Groceries"));
    }

    [Fact]
    public void EnsureOpen_WhenClosed_ShouldThrowDomainException()
    {
        // Arrange
        var budget = NewClosedBudget();

        // Act & Assert
        var ex = Should.Throw<DomainException>(budget.EnsureOpen);
        ex.Message.ShouldBe("This operation is not allowed on a closed budget.");
    }

    [Fact]
    public void Close_WhenAlreadyClosed_ShouldThrowDomainException()
    {
        // Arrange
        var budget = NewClosedBudget();

        // Act & Assert
        var ex = Should.Throw<DomainException>(() => budget.Close("Again", ContinuedFunds(budget), new Dictionary<Guid, Balance>()));
        ex.Message.ShouldBe("This operation is not allowed on a closed budget.");
    }

    [Fact]
    public void Close_WhenNoActiveAccount_ShouldThrowDomainException()
    {
        // Arrange
        var budget = NewBudget([new(0, "EUR")]);
        var account = budget.Accounts.Single();
        budget.UpdateAccount(account, account.Name, isArchived: true);

        // Act & Assert
        var ex = Should.Throw<DomainException>(() => budget.Close("Next", ContinuedFunds(budget), new Dictionary<Guid, Balance>()));
        ex.Message.ShouldBe("A budget needs an active account to be closed.");
    }

    [Fact]
    public void Close_WhenContinuedFundIsArchived_ShouldThrowDomainException()
    {
        // Arrange
        var budget = NewBudget([new(0, "EUR")]);
        var rent = budget.Funds.Single(x => x.Name == "Rent");
        budget.UpdateFund(rent, "Rent", isArchived: true);

        // Act & Assert
        var ex = Should.Throw<DomainException>(() => budget.Close("Next", [("Rent", rent.Id)], new Dictionary<Guid, Balance>()));
        ex.Message.ShouldBe("Only an active fund of the closed budget can be continued.");
    }

    [Fact]
    public void Close_WhenFundIsContinuedTwice_ShouldThrowDomainException()
    {
        // Arrange
        var budget = NewBudget([new(0, "EUR")]);
        var food = budget.Funds.Single(x => x.Name == "Food").Id;

        // Act & Assert
        var ex = Should.Throw<DomainException>(() => budget.Close("Next", [("Food", food), ("Groceries", food)], new Dictionary<Guid, Balance>()));
        ex.Message.ShouldBe("A fund of the closed budget can be continued only once.");
    }

    [Fact]
    public void Close_WhenFundNamesRepeat_ShouldThrowDomainException()
    {
        // Arrange
        var budget = NewBudget([new(0, "EUR")]);

        // Act & Assert
        var ex = Should.Throw<DomainException>(() => budget.Close("Next", [("Food", null), ("Food", null)], new Dictionary<Guid, Balance>()));
        ex.Message.ShouldBe("Fund with name Food already exists in the budget.");
    }

    [Fact]
    public void Close_WhenAccountIsArchived_ShouldSkipIt()
    {
        // Arrange
        var budget = NewBudget([new(0, "EUR"), new(0, "EUR")]);
        var archivedAccount = budget.Accounts.First();
        budget.UpdateAccount(archivedAccount, archivedAccount.Name, isArchived: true);

        // Act
        var successor = budget.Close("Next", ContinuedFunds(budget), new Dictionary<Guid, Balance>());

        // Assert
        successor.Accounts.Select(x => x.Name).ShouldBe(["Account 1"]);
    }

    [Fact]
    public void Close_WhenAccountIsExcluded_ShouldNotCopyIt()
    {
        // Arrange
        var budget = NewBudget([new(0, "EUR"), new(0, "EUR")]);
        var excluded = budget.Accounts.First().Id;

        // Act
        var successor = budget.Close("Next", ContinuedFunds(budget), new Dictionary<Guid, Balance>(), [excluded]);

        // Assert
        successor.Accounts.Select(x => x.Name).ShouldBe(["Account 1"]);
    }

    [Fact]
    public void Close_WhenExcludedAccountIsNotActiveInBudget_ShouldThrowDomainException()
    {
        // Arrange
        var budget = NewBudget([new(0, "EUR")]);

        // Act & Assert
        var ex = Should.Throw<DomainException>(() => budget.Close("Next", ContinuedFunds(budget), new Dictionary<Guid, Balance>(), [Guid.NewGuid()]));
        ex.Message.ShouldBe("Only an active account of the closed budget can be excluded.");
    }

    [Fact]
    public void Close_WhenEveryAccountIsExcluded_ShouldThrowDomainException()
    {
        // Arrange
        var budget = NewBudget([new(0, "EUR")]);
        var account = budget.Accounts.Single().Id;

        // Act & Assert
        var ex = Should.Throw<DomainException>(() => budget.Close("Next", ContinuedFunds(budget), new Dictionary<Guid, Balance>(), [account]));
        ex.Message.ShouldBe("A closed budget needs an account to continue.");
    }

    [Fact]
    public void Close_WhenAccountHasManyCurrencies_ShouldOpenWithEach()
    {
        // Arrange
        var budget = NewBudget([new(0, "EUR")]);
        var balances = new Dictionary<Guid, Balance> { [budget.Accounts.Single().Id] = new([new(5, "USD"), new(10, "EUR")]) };

        // Act
        var successor = budget.Close("Next", ContinuedFunds(budget), balances);

        // Assert
        successor.Accounts.Single().Transactions.ShouldSatisfyAllConditions(
            x => x.Select(t => t.Value).ShouldBe([new Money(10, "EUR"), new Money(5, "USD")]),
            x => x.ShouldAllBe(t => t.IsInitial));
    }

    [Fact]
    public void Close_WhenAccountHasNoBalance_ShouldOpenWithoutTransactions()
    {
        // Arrange
        var budget = NewBudget([new(0, "EUR")]);

        // Act
        var successor = budget.Close("Next", ContinuedFunds(budget), new Dictionary<Guid, Balance>());

        // Assert
        successor.Accounts.Single().Transactions.ShouldBeEmpty();
    }

    [Fact]
    public void Close_WhenTemplateUsesFundThatIsNotContinued_ShouldSkipTemplate()
    {
        // Arrange
        var budget = NewBudget([new(0, "EUR")]);
        var food = budget.Funds.Single(x => x.Name == "Food");
        var rent = budget.Funds.Single(x => x.Name == "Rent");
        budget.AddAllocationTemplate("Kept", [new AllocationStepDTO(food.Id, 0, AllocationStepType.Remainder)], [.. budget.Funds]);
        budget.AddAllocationTemplate("Skipped", [new AllocationStepDTO(rent.Id, 0, AllocationStepType.Remainder)], [.. budget.Funds]);

        // Act
        var successor = budget.Close("Next", [("Food", food.Id), ("Rent", null)], new Dictionary<Guid, Balance>());

        // Assert
        successor.AllocationTemplates.Select(x => x.Name).ShouldBe(["Kept"]);
    }

    private static Budget NewBudget(Money[] balances)
        => Budget.Create(Guid.NewGuid(), "Budget", balances.Select((x, i) => ($"Account {i}", x)), FundNames);

    private static (string Name, Guid? ContinuedFundId)[] ContinuedFunds(Budget budget)
        => [.. budget.Funds.Select(x => (x.Name, (Guid?)x.Id))];

    private static Budget NewClosedBudget()
    {
        var budget = NewBudget([new(0, "EUR")]);
        budget.Close("Next", ContinuedFunds(budget), new Dictionary<Guid, Balance>());
        return budget;
    }
}
