using BudgetManager.Domain;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Models;
using Shouldly;

namespace BudgetManager.UnitTests.Domain;

public class LedgerTests
{
    private static readonly (string Name, IEnumerable<string> FundNames)[] Budgets =
    [
        ("Household", ["Food", "Rent"]),
        ("Travel", ["Flights", "Food"]),
    ];

    [Fact]
    public void Create_WhenAccountNamesAreNotUnique_ShouldThrowDomainException()
    {
        // Act & Assert
        var ex = Should.Throw<DomainException>(() =>
            Ledger.Create(Guid.NewGuid(), "Ledger", [("Cash", new Money(1, "EUR")), ("Cash", new Money(2, "EUR"))], Budgets));
        ex.Message.ShouldBe("Account with name Cash already exists in the ledger.");
    }

    [Fact]
    public void Create_WhenBudgetNamesAreNotUnique_ShouldThrowDomainException()
    {
        // Act & Assert
        var ex = Should.Throw<DomainException>(() =>
            Ledger.Create(Guid.NewGuid(), "Ledger", [], [("Travel", ["Flights"]), ("Travel", ["Food"])]));
        ex.Message.ShouldBe("Budget with name Travel already exists in the ledger.");
    }

    public sealed class InvalidInitialBalanceAllocations : TheoryData<Money[], (string, string, Money)[], string>
    {
        public InvalidInitialBalanceAllocations()
        {
            const string name = "Initial allocation to Household / Food";
            Money[] eur100 = [new(100, "EUR")];

            Add(eur100, [], "Initial allocations in EUR must add up to 100 (got 0).");
            Add(eur100, [("Household", "Food", new(0, "EUR"))], $"{name} amount must be positive.");
            Add(eur100, [("Household", "Food", new(-1, "EUR"))], $"{name} amount must be positive.");
            Add(eur100, [("Household", "Flights", new(100, "EUR"))], "Initial allocation to Household / Flights does not match any fund of the ledger's budgets.");
            Add(eur100, [("Missing", "Food", new(100, "EUR"))], "Initial allocation to Missing / Food does not match any fund of the ledger's budgets.");
            Add(eur100, [("Household", "Food", new(50, "EUR")), ("Household", "Food", new(50, "EUR"))], "Initial allocations must have unique funds per currency.");
            Add(eur100, [("Household", "Food", new(100, "EUR")), ("Household", "Food", new(10, "USD"))], "Nothing to allocate in USD.");
            Add([new(0, "EUR")], [("Household", "Food", new(10, "EUR"))], "Nothing to allocate in EUR.");
            Add([new(-100, "EUR")], [("Household", "Food", new(10, "EUR"))], "Nothing to allocate in EUR.");
            Add(eur100, [("Household", "Food", new(60, "EUR"))], "Initial allocations in EUR must add up to 100 (got 60).");
            Add(eur100, [("Household", "Food", new(60, "EUR")), ("Household", "Rent", new(50, "EUR"))], "Initial allocations in EUR must add up to 100 (got 110).");
            Add([new(100, "EUR"), new(50, "USD")], [("Household", "Food", new(100, "EUR"))], "Initial allocations in USD must add up to 50 (got 0).");
        }
    }

    [Theory]
    [ClassData(typeof(InvalidInitialBalanceAllocations))]
    public void AllocateInitialBalances_WhenAllocationsAreInvalid_ShouldThrowDomainException(Money[] balances, (string, string, Money)[] allocations, string expectedException)
    {
        // Arrange
        var ledger = NewLedger(balances);

        // Act & Assert
        var ex = Should.Throw<DomainException>(() => ledger.AllocateInitialBalances(allocations));
        ex.Message.ShouldBe(expectedException);
    }

    public sealed class ValidInitialBalanceAllocations : TheoryData<Money[], (string, string, Money)[]>
    {
        public ValidInitialBalanceAllocations()
        {
            Add([new(0, "EUR")], []);
            Add([new(-100, "EUR")], []);
            Add([new(100, "EUR")], [("Household", "Food", new(100, "EUR"))]);
            Add([new(100, "EUR")], [("Household", "Food", new(60, "EUR")), ("Travel", "Food", new(40, "EUR"))]);
            Add([new(100, "EUR"), new(-40, "EUR")], [("Household", "Food", new(60, "EUR"))]);
            Add([new(100, "EUR"), new(50, "USD")], [("Household", "Food", new(100, "EUR")), ("Household", "Food", new(50, "USD"))]);
        }
    }

    [Theory]
    [ClassData(typeof(ValidInitialBalanceAllocations))]
    public void AllocateInitialBalances_WhenAllocationsAreValid_ShouldCreateAnAllocationPerCurrency(Money[] balances, (string, string, Money Value)[] allocations)
    {
        // Arrange
        var ledger = NewLedger(balances);

        // Act
        var result = ledger.AllocateInitialBalances(allocations);

        // Assert
        result.Select(x => new Money(x.Total, x.Currency)).ShouldBe(
            allocations.GroupBy(x => x.Value.Currency).Select(x => new Money(x.Sum(a => a.Value.Amount), x.Key)));
    }

    [Fact]
    public void UpdateAccount_WhenAccountStaysArchived_And_NameChanges_ShouldThrowDomainException()
    {
        // Arrange
        var ledger = NewLedger([new(100, "EUR")]);
        var account = ledger.Accounts.Single();
        ledger.UpdateAccount(account, account.Name, isArchived: true);

        // Act & Assert
        var ex = Should.Throw<DomainException>(() => ledger.UpdateAccount(account, "Renamed", isArchived: true));
        ex.Message.ShouldBe("This operation is not allowed on an archived account.");
    }

    [Fact]
    public void UpdateAccount_WhenAccountStaysArchived_And_NameIsTheSame_ShouldKeepIt()
    {
        // Arrange
        var ledger = NewLedger([new(100, "EUR")]);
        var account = ledger.Accounts.Single();
        ledger.UpdateAccount(account, account.Name, isArchived: true);

        // Act
        ledger.UpdateAccount(account, account.Name, isArchived: true);

        // Assert
        account.IsArchived.ShouldBeTrue();
    }

    [Fact]
    public void UpdateAccount_WhenArchivedAccountIsRestored_And_NameChanges_ShouldRestoreIt_And_RenameIt()
    {
        // Arrange
        var ledger = NewLedger([new(100, "EUR")]);
        var account = ledger.Accounts.Single();
        ledger.UpdateAccount(account, account.Name, isArchived: true);

        // Act
        ledger.UpdateAccount(account, "Renamed", isArchived: false);

        // Assert
        account.ShouldSatisfyAllConditions(
            x => x.IsArchived.ShouldBeFalse(),
            x => x.Name.ShouldBe("Renamed"));
    }

    [Fact]
    public void Restore_WhenAccountIsGiven_ShouldAddItWithoutTransactions()
    {
        // Act
        var ledger = Ledger.Restore(Guid.NewGuid(), "Ledger", ["Cash"], Budgets);

        // Assert
        ledger.Accounts.Single().ShouldSatisfyAllConditions(
            x => x.Name.ShouldBe("Cash"),
            x => x.Transactions.ShouldBeEmpty());
    }

    [Fact]
    public void Restore_WhenItemsAreGiven_ShouldKeepTheirOrder()
    {
        // Act
        var ledger = Ledger.Restore(Guid.NewGuid(), "Ledger", ["Wallet", "Bank", "Cash"], Budgets);

        // Assert
        ledger.ShouldSatisfyAllConditions(
            x => x.Accounts.Select(a => (a.Name, a.Sequence)).ShouldBe([("Wallet", 0), ("Bank", 1), ("Cash", 2)]),
            x => x.Budgets.Select(b => (b.Name, b.Sequence)).ShouldBe([("Household", 0), ("Travel", 1)]),
            x => x.Budgets.Last().Funds.Select(f => (f.Name, f.Sequence)).ShouldBe([("Flights", 0), ("Food", 1)]));
    }

    [Fact]
    public void Restore_WhenBudgetNamesAreNotUnique_ShouldThrowDomainException()
    {
        // Act & Assert
        var ex = Should.Throw<DomainException>(() =>
            Ledger.Restore(Guid.NewGuid(), "Ledger", [], [("Travel", ["Flights"]), ("Travel", ["Food"])]));
        ex.Message.ShouldBe("Budget with name Travel already exists in the ledger.");
    }

    [Fact]
    public void RestoreArchived_WhenArchivedAccountsShareName_ShouldArchiveThem()
    {
        // Arrange
        var ledger = Ledger.Restore(Guid.NewGuid(), "Ledger", ["Cash", "Cash"], Budgets);

        // Act
        ledger.RestoreArchived(ledger.Accounts.Select(x => x.Id).ToHashSet(), new HashSet<Guid>());

        // Assert
        ledger.Accounts.ShouldAllBe(x => x.IsArchived);
    }

    [Fact]
    public void RestoreArchived_WhenActiveAccountsShareName_ShouldThrowDomainException()
    {
        // Arrange
        var ledger = Ledger.Restore(Guid.NewGuid(), "Ledger", ["Cash", "Cash"], Budgets);

        // Act & Assert
        var ex = Should.Throw<DomainException>(() => ledger.RestoreArchived(new HashSet<Guid>(), new HashSet<Guid>()));
        ex.Message.ShouldBe("Account with name Cash already exists in the ledger.");
    }

    [Fact]
    public void RestoreArchived_WhenActiveFundsShareName_ShouldThrowDomainException()
    {
        // Arrange
        var ledger = Ledger.Restore(Guid.NewGuid(), "Ledger", [], [("Household", ["Food", "Food"])]);

        // Act & Assert
        var ex = Should.Throw<DomainException>(() => ledger.RestoreArchived(new HashSet<Guid>(), new HashSet<Guid>()));
        ex.Message.ShouldBe("Fund names in a budget must be unique.");
    }

    private static Ledger NewLedger(Money[] balances)
        => Ledger.Create(Guid.NewGuid(), "Ledger", balances.Select((x, i) => ($"Account {i}", x)), Budgets);
}
