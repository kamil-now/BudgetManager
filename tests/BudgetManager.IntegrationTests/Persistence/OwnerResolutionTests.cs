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
    public async Task OwnerSelector_WhenEntityBelongsToABudget_ShouldSelectTheOwnerOfTheBudget()
    {
        // Arrange
        var dbContext = GetContext();
        var budget = await SeedBudgetAsync(dbContext);
        var account = AccountOf(budget);
        var fund = FundOf(budget);
        AllocationStepDTO[] steps = [new(fund.Id, 0, AllocationStepType.Remainder, null)];
        var transfer = AccountTransfer.Transfer(account, AccountOf(budget, "Card"), new Money(1, "EUR"), Date, null);
        var allocation = Allocation.Create(budget.Id, new Money(1, "EUR"), Date, null, steps, [fund]);
        var template = budget.AddAllocationTemplate("Salary", steps, [fund]);
        var position = Position.Create(account, fund, "Bond", Date, new Money(1, "EUR"));
        dbContext.AddRange(transfer, allocation, template, position);
        await dbContext.SaveChangesAsync(CancellationToken.None);

        // Act
        Guid[] ownerIds =
        [
            await SelectOwnerIdAsync<Budget>(budget.Id),
            await SelectOwnerIdAsync<Account>(account.Id),
            await SelectOwnerIdAsync<AccountTransaction>(transfer.ExpenseId),
            await SelectOwnerIdAsync<AccountTransfer>(transfer.Id),
            await SelectOwnerIdAsync<Fund>(fund.Id),
            await SelectOwnerIdAsync<Allocation>(allocation.Id),
            await SelectOwnerIdAsync<FundTransaction>(allocation.Transactions.Single().Id),
            await SelectOwnerIdAsync<AllocationTemplate>(template.Id),
            await SelectOwnerIdAsync<Position>(position.Id)
        ];

        // Assert
        ownerIds.ShouldAllBe(x => x == budget.OwnerId);
    }

    private Task<Guid> SelectOwnerIdAsync<T>(Guid id) where T : Entity, IAccessControlled<T>
        => GetContext().Set<T>().Where(x => x.Id == id).Select(T.OwnerSelector).SingleAsync();
}
