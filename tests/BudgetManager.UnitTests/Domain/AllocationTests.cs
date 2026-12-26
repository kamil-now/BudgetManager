using BudgetManager.Application.Models;
using BudgetManager.Domain;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Enums;
using BudgetManager.Domain.Models;
using Shouldly;

namespace BudgetManager.UnitTests.Domain;

public class AllocationTests
{
    private static readonly Guid LedgerId = Guid.NewGuid();
    private static readonly Guid Food = Guid.NewGuid();
    private static readonly Guid Rent = Guid.NewGuid();
    private static readonly DateTimeOffset Date = new(2026, 3, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void CreateInitial_WhenCalled_ShouldCreateInitialAllocationWithDefaultDate()
    {
        // Act
        var allocation = Allocation.CreateInitial(LedgerId, "EUR", [new FundAmount(Food, 30), new FundAmount(Rent, 70)]);

        // Assert
        allocation.ShouldSatisfyAllConditions(
            x => x.LedgerId.ShouldBe(LedgerId),
            x => x.Currency.ShouldBe("EUR"),
            x => x.IsInitial.ShouldBeTrue(),
            x => x.Date.ShouldBe(default),
            x => x.Total.ShouldBe(100));
    }

    [Fact]
    public void CreateInitial_WhenCalled_ShouldStoreFixedStepsAndTheirAmounts()
    {
        // Act
        var allocation = Allocation.CreateInitial(LedgerId, "EUR", [new FundAmount(Food, 30), new FundAmount(Rent, 70)]);

        // Assert
        allocation.ShouldSatisfyAllConditions(
            x => x.Steps.Select(s => (s.FundId, s.Sequence, s.Type, s.Value)).ShouldBe([
                (Food, 0, AllocationStepType.Fixed, 30m),
                (Rent, 1, AllocationStepType.Fixed, 70m)]),
            x => x.Transactions.Select(t => (t.FundId, t.Amount)).ShouldBe([(Food, 30m), (Rent, 70m)]));
    }

    [Fact]
    public void Update_WhenAllocationIsInitial_And_DateChanges_ShouldThrowDomainException()
    {
        // Arrange
        var allocation = Allocation.CreateInitial(LedgerId, "EUR", [new FundAmount(Food, 30)]);

        // Act & Assert
        var ex = Should.Throw<DomainException>(() => allocation.Update(new Money(30, "EUR"), Date, null, [], []));
        ex.Message.ShouldBe("Initial allocation date cannot be changed.");
    }

    [Fact]
    public void CreateForIncome_WhenTransactionIsExpense_ShouldThrowDomainException()
    {
        // Arrange
        var expense = AccountTransaction.Create(NewAccount(), new Money(-10, "EUR"), Date, "Lunch");

        // Act & Assert
        var ex = Should.Throw<DomainException>(() => Allocation.CreateForIncome(expense, [new AllocationStepDTO(Food, 0, AllocationStepType.Remainder, null)], []));
        ex.Message.ShouldBe("Only an income can be allocated to funds.");
    }

    [Fact]
    public void CreateForIncome_WhenTransactionIsInitialBalance_ShouldThrowDomainException()
    {
        // Arrange
        var initial = NewAccount().Transactions.Single();

        // Act & Assert
        var ex = Should.Throw<DomainException>(() => Allocation.CreateForIncome(initial, [new AllocationStepDTO(Food, 0, AllocationStepType.Remainder, null)], []));
        ex.Message.ShouldBe("Initial balance cannot be allocated to funds.");
    }

    [Fact]
    public void CreateForIncome_WhenStepTakesMoneyBack_ShouldThrowDomainException()
    {
        // Arrange
        var income = AccountTransaction.Create(NewAccount(), new Money(100, "EUR"), Date, "Salary");

        // Act & Assert
        var ex = Should.Throw<DomainException>(() => Allocation.CreateForIncome(income, [new AllocationStepDTO(Food, 0, AllocationStepType.Fixed, -30)], []));
        ex.Message.ShouldBe("Allocation step amount must be greater than zero.");
    }

    [Fact]
    public void CreateForIncome_WhenFundIsNotInLedger_ShouldThrowDomainException()
    {
        // Arrange
        var income = AccountTransaction.Create(NewAccount(), new Money(100, "EUR"), Date, "Salary");

        // Act & Assert
        var ex = Should.Throw<DomainException>(() => Allocation.CreateForIncome(income, [new AllocationStepDTO(Food, 0, AllocationStepType.Remainder, null)], []));
        ex.Message.ShouldBe("Allocated funds must belong to a budget in the ledger.");
    }

    [Fact]
    public void RestoreForIncome_WhenTransactionIsExpense_ShouldThrowDomainException()
    {
        // Arrange
        var expense = AccountTransaction.Create(NewAccount(), new Money(-10, "EUR"), Date, "Lunch");

        // Act & Assert
        var ex = Should.Throw<DomainException>(() => Allocation.RestoreForIncome(expense, [new AllocationStepDTO(Food, 0, AllocationStepType.Remainder, null)], [], []));
        ex.Message.ShouldBe("Only an income can be allocated to funds.");
    }

    [Fact]
    public void RestoreForIncome_WhenTransactionIsInitialBalance_ShouldThrowDomainException()
    {
        // Arrange
        var initial = NewAccount().Transactions.Single();

        // Act & Assert
        var ex = Should.Throw<DomainException>(() => Allocation.RestoreForIncome(initial, [new AllocationStepDTO(Food, 0, AllocationStepType.Remainder, null)], [], []));
        ex.Message.ShouldBe("Initial balance cannot be allocated to funds.");
    }

    private static Account NewAccount()
        => Ledger.Create(Guid.NewGuid(), "Ledger", [("Cash", new Money(100, "EUR"))], []).Accounts.Single();
}
