using BudgetManager.Application.Models;
using BudgetManager.Application.Validators;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Interfaces;
using BudgetManager.Domain.Models;
using BudgetManager.Domain.Services;

namespace BudgetManager.Application.Handlers;

internal static class AllocationSteps
{
    public static async Task<IReadOnlyList<AllocationRule>> ResolveAsync(
        IEntityStore store,
        AllocationDTO allocation,
        Money total,
        Guid ledgerId,
        CancellationToken cancellationToken)
    {
        var steps = allocation switch
        {
            { TemplateId: { } templateId } => await FromTemplateAsync(store, templateId, ledgerId, cancellationToken),
            _ => await FromLinesAsync(store, allocation.Lines ?? [], ledgerId, cancellationToken)
        };

        if (!steps.Any(x => x.Value < 0))
        {
            EnsureReachesMinimum(total, steps);
        }

        return steps;
    }

    public static async Task EnsureValidAsync(IEntityStore store, Allocation allocation, CancellationToken cancellationToken)
    {
        if (allocation.Transactions.Count == 0)
        {
            throw new ValidationException("Allocation does not allocate anything to funds.");
        }

        var funded = allocation.Transactions.Where(x => x.Value.Amount > 0).Select(x => x.FundId).Distinct().ToArray();
        if (await store.ExistsAsync<Fund>(x => funded.Contains(x.Id) && x.IsArchived, cancellationToken))
        {
            throw new ValidationException("An archived fund cannot get new money.");
        }
    }

    private static async Task<IReadOnlyList<AllocationRule>> FromTemplateAsync(IEntityStore store, Guid templateId, Guid ledgerId, CancellationToken cancellationToken)
    {
        if (!await store.ExistsAsync<LedgerAllocationTemplate>(x => x.Id == templateId && x.LedgerId == ledgerId, cancellationToken))
        {
            throw new ValidationException("Allocation template must belong to the account's ledger.");
        }

        var template = await store.GetAsync<LedgerAllocationTemplate>(templateId, [x => x.Lines], cancellationToken);
        return template.ToRules();
    }

    private static async Task<IReadOnlyList<AllocationRule>> FromLinesAsync(
        IEntityStore store,
        IEnumerable<AllocationStepDTO> lines,
        Guid ledgerId,
        CancellationToken cancellationToken)
    {
        var steps = lines.Select(x => x.ToRule()).ToArray();
        await store.EnsureFundsOfLedgerAsync(steps.Select(x => x.FundId), ledgerId, cancellationToken);
        return steps;
    }

    private static void EnsureReachesMinimum(Money total, IReadOnlyList<AllocationRule> rules)
    {
        var minimum = AllocationCalculator.Minimum(rules);
        if (total.Amount < minimum)
        {
            throw new ValidationException(FormattableString.Invariant(
                $"Amount {total.Amount:0.##} {total.Currency} is below the allocation's minimum of {minimum:0.##} {total.Currency}."));
        }
    }
}
