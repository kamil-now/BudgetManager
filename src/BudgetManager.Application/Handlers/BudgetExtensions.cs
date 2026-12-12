using BudgetManager.Application.Models;
using BudgetManager.Application.Validators;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Interfaces;

namespace BudgetManager.Application.Handlers;

internal static class BudgetExtensions
{
    /// <summary>
    /// Adds the validated funds to a new budget.
    /// </summary>
    public static void AddFunds(this Budget budget, IEnumerable<CreateFundDTO> funds)
    {
        foreach (var fund in funds)
        {
            budget.AddFund(fund.Name);
        }
    }

    public static async Task EnsureFundsOfLedgerAsync(this IEntityStore store, IEnumerable<Guid> fundIds, Guid ledgerId, CancellationToken cancellationToken)
    {
        var ids = fundIds.Distinct().ToArray();
        var funds = await store.GetAsync<Fund>(x => ids.Contains(x.Id) && x.Budget.LedgerId == ledgerId, cancellationToken);
        if (funds.Count() != ids.Length)
        {
            throw new ValidationException("Allocated funds must belong to a budget in the ledger.");
        }
    }

    /// <summary>
    /// Deletes the funds with their rows, which deallocates what they hold, then the allocations that had rows only in
    /// those funds. A fund that an allocation template uses cannot be deleted.
    /// </summary>
    public static async Task DeleteFundsAsync(this IEntityStore store, Guid ledgerId, Guid[] fundIds, CancellationToken cancellationToken)
    {
        if (await store.ExistsAsync<LedgerAllocationTemplateLine>(x => fundIds.Contains(x.FundId), cancellationToken))
        {
            throw new ValidationException("A fund used by an allocation template cannot be deleted, archive it instead.");
        }

        var allocations = await store.GetAsync<Allocation>(
            x => x.LedgerId == ledgerId
                && x.Transactions.Any(t => fundIds.Contains(t.FundId))
                && x.Transactions.All(t => fundIds.Contains(t.FundId)),
            cancellationToken);
        foreach (var allocation in allocations)
        {
            await store.DeleteAsync<Allocation>(allocation.Id, cancellationToken);
        }

        foreach (var fundId in fundIds)
        {
            await store.DeleteAsync<Fund>(fundId, cancellationToken);
        }
    }
}
