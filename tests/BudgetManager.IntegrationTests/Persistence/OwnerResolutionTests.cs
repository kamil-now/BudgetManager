using BudgetManager.Application.Models;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Enums;
using BudgetManager.Domain.Interfaces;
using BudgetManager.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Persistence;

public class OwnerResolutionTests(ITestOutputHelper testOutputHelper, PersistenceFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    [Fact]
    public async Task OwnerSelector_WhenEntityBelongsToALedger_ShouldSelectTheOwnerOfTheLedger()
    {
        // Arrange
        var dbContext = GetContext();
        var ledger = await SeedLedgerAsync(dbContext);
        var account = AccountOf(ledger);
        var fund = FundOf(ledger);
        AllocationStepDTO[] steps = [new(fund.Id, 0, AllocationStepType.Remainder, null)];
        var transfer = AccountTransfer.Transfer(account, AccountOf(ledger, "Card"), new Money(1, "EUR"), Date, null);
        var allocation = Allocation.Create(ledger.Id, new Money(1, "EUR"), Date, null, steps, [fund]);
        var template = ledger.AddAllocationTemplate("Salary", steps, [fund]);
        dbContext.AddRange(transfer, allocation, template);
        await dbContext.SaveChangesAsync(CancellationToken.None);

        // Act
        Guid[] ownerIds =
        [
            await SelectOwnerIdAsync<Ledger>(ledger.Id),
            await SelectOwnerIdAsync<Account>(account.Id),
            await SelectOwnerIdAsync<AccountTransaction>(transfer.ExpenseId),
            await SelectOwnerIdAsync<AccountTransfer>(transfer.Id),
            await SelectOwnerIdAsync<Budget>(fund.BudgetId),
            await SelectOwnerIdAsync<Fund>(fund.Id),
            await SelectOwnerIdAsync<Allocation>(allocation.Id),
            await SelectOwnerIdAsync<FundTransaction>(allocation.Transactions.Single().Id),
            await SelectOwnerIdAsync<AllocationTemplate>(template.Id)
        ];

        // Assert
        ownerIds.ShouldAllBe(x => x == ledger.OwnerId);
    }

    private Task<Guid> SelectOwnerIdAsync<T>(Guid id) where T : Entity, IAccessControlled<T>
        => GetContext().Set<T>().Where(x => x.Id == id).Select(T.OwnerSelector).SingleAsync();
}
