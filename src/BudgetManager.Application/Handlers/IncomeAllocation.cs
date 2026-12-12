using BudgetManager.Application.Models;
using BudgetManager.Application.Validators;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Interfaces;
using BudgetManager.Domain.Models;
using BudgetManager.Domain.Services;

namespace BudgetManager.Application.Handlers;

internal static class IncomeAllocation
{
    public static async Task<IReadOnlyList<FundAmount>> SplitAsync(
        IEntityStore store,
        AllocationInput allocation,
        Money income,
        Guid ledgerId,
        CancellationToken cancellationToken)
    {
        var amounts = allocation switch
        {
            { TemplateId: { } templateId } => await FromTemplateAsync(store, templateId, income, ledgerId, cancellationToken),
            _ => await FromLinesAsync(store, allocation.Lines ?? [], income, ledgerId, cancellationToken)
        };

        var funded = amounts.Where(x => x.Amount > 0).Select(x => x.FundId).Distinct().ToArray();
        if (await store.ExistsAsync<Fund>(x => funded.Contains(x.Id) && x.IsArchived, cancellationToken))
        {
            throw new ValidationException("An archived fund cannot get new money.");
        }

        return amounts;
    }

    public static IEnumerable<FundTransaction> ToFundTransactions(this IEnumerable<FundAmount> amounts, AccountTransaction income)
        => amounts.Select(x => FundTransaction.Allocate(x.FundId, new Money(x.Amount, income.Value.Currency), income));

    private static async Task<IReadOnlyList<FundAmount>> FromTemplateAsync(IEntityStore store, Guid templateId, Money income, Guid ledgerId, CancellationToken cancellationToken)
    {
        if (!await store.ExistsAsync<LedgerAllocationTemplate>(x => x.Id == templateId && x.LedgerId == ledgerId, cancellationToken))
        {
            throw new ValidationException("Allocation template must belong to the account's ledger.");
        }

        var template = await store.GetAsync<LedgerAllocationTemplate>(templateId, [x => x.Lines], cancellationToken);

        return Split(income, template.ToRules());
    }

    private static void EnsureReachesMinimum(Money income, IReadOnlyList<AllocationRule> rules)
    {
        var minimum = AllocationCalculator.Minimum(rules);
        if (income.Amount < minimum)
        {
            throw new ValidationException(FormattableString.Invariant(
                $"Amount {income.Amount:0.##} {income.Currency} is below the allocation's minimum of {minimum:0.##} {income.Currency}."));
        }
    }

    private static IReadOnlyList<FundAmount> Split(Money income, IReadOnlyList<AllocationRule> rules)
    {
        EnsureReachesMinimum(income, rules);

        return AllocationCalculator.Allocate(income.Amount, rules);
    }

    private static async Task<IReadOnlyList<FundAmount>> FromLinesAsync(
        IEntityStore store,
        IEnumerable<AllocationLineInput> lines,
        Money income,
        Guid ledgerId,
        CancellationToken cancellationToken)
    {
        var rules = lines.Select(x => x.ToRule()).ToArray();
        await store.EnsureFundsOfLedgerAsync(rules.Select(x => x.FundId), ledgerId, cancellationToken);

        IReadOnlyList<FundAmount> amounts = rules.Any(x => x.Value < 0)
            ? [.. rules.Where(x => x.Value != 0).Select(x => new FundAmount(x.FundId, x.Value))]
            : Split(income, rules);
        if (amounts.Count == 0)
        {
            throw new ValidationException("Allocation does not allocate anything to funds.");
        }

        return amounts;
    }
}
