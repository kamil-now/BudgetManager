using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Persistence;

public class BudgetPersistenceTests(ITestOutputHelper testOutputHelper, PersistenceFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    [Fact]
    public async Task Delete_WhenBudgetHasFunds_DeletesFunds()
    {
        // Arrange
        var (user, ledger, budget) = NewBudget();
        var fund = new Fund
        {
            BudgetId = budget.Id,
            Name = $"Fund {Guid.NewGuid()}"
        };
        var dbContext = GetContext();
        dbContext.Users.Add(user);
        dbContext.Ledgers.Add(ledger);
        dbContext.Budgets.Add(budget);
        dbContext.Funds.Add(fund);
        await dbContext.SaveChangesAsync(CancellationToken.None);

        // Act
        var other = GetContext();
        other.Budgets.Remove(await other.Budgets.SingleAsync(x => x.Id == budget.Id));
        await other.SaveChangesAsync(CancellationToken.None);

        // Assert
        var result = GetContext();
        (await result.Funds.AnyAsync(x => x.Id == fund.Id)).ShouldBeFalse();
    }

    [Fact]
    public async Task Delete_WhenFundHasLedgerAllocationTemplateLines_DeletesLines()
    {
        // Arrange
        var (user, ledger, budget) = NewBudget();
        var (fund, template, line) = NewAllocation(ledger, budget);
        var dbContext = GetContext();
        dbContext.Users.Add(user);
        dbContext.Ledgers.Add(ledger);
        dbContext.Budgets.Add(budget);
        dbContext.Funds.Add(fund);
        dbContext.LedgerAllocationTemplates.Add(template);
        dbContext.LedgerAllocationTemplateLines.Add(line);
        await dbContext.SaveChangesAsync(CancellationToken.None);

        // Act
        var other = GetContext();
        other.Funds.Remove(await other.Funds.SingleAsync(x => x.Id == fund.Id));
        await other.SaveChangesAsync(CancellationToken.None);

        // Assert
        var result = GetContext();
        (await result.LedgerAllocationTemplateLines.AnyAsync(x => x.Id == line.Id)).ShouldBeFalse();
        (await result.LedgerAllocationTemplates.AnyAsync(x => x.Id == template.Id)).ShouldBeTrue();
    }

    [Fact]
    public async Task Delete_WhenBudgetFundHasLedgerAllocationTemplateLines_DeletesLines()
    {
        // Arrange
        var (user, ledger, budget) = NewBudget();
        var (fund, template, line) = NewAllocation(ledger, budget);
        var dbContext = GetContext();
        dbContext.Users.Add(user);
        dbContext.Ledgers.Add(ledger);
        dbContext.Budgets.Add(budget);
        dbContext.Funds.Add(fund);
        dbContext.LedgerAllocationTemplates.Add(template);
        dbContext.LedgerAllocationTemplateLines.Add(line);
        await dbContext.SaveChangesAsync(CancellationToken.None);

        // Act
        var other = GetContext();
        other.Budgets.Remove(await other.Budgets.SingleAsync(x => x.Id == budget.Id));
        await other.SaveChangesAsync(CancellationToken.None);

        // Assert
        var result = GetContext();
        (await result.LedgerAllocationTemplateLines.AnyAsync(x => x.Id == line.Id)).ShouldBeFalse();
    }

    private static (User User, Ledger Ledger, Budget Budget) NewBudget()
    {
        var user = new User
        {
            Name = "Test User",
            Email = $"test@email{Guid.NewGuid()}",
            HashedPassword = "Test Hashed Password"
        };
        var ledger = new Ledger { OwnerId = user.Id, Name = $"Ledger {Guid.NewGuid()}" };
        var budget = new Budget { LedgerId = ledger.Id, Name = $"Budget {Guid.NewGuid()}" };
        return (user, ledger, budget);
    }

    private static (Fund Fund, LedgerAllocationTemplate Template, LedgerAllocationTemplateLine Line) NewAllocation(Ledger ledger, Budget budget)
    {
        var fund = new Fund { BudgetId = budget.Id, Name = $"Fund {Guid.NewGuid()}" };
        var template = new LedgerAllocationTemplate { LedgerId = ledger.Id, Name = "Template" };
        var line = new LedgerAllocationTemplateLine
        {
            LedgerAllocationTemplateId = template.Id,
            FundId = fund.Id,
            Sequence = 0,
            Type = AllocationType.Fixed,
            Amount = 100
        };
        return (fund, template, line);
    }
}
