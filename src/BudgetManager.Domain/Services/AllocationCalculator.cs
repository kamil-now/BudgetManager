using BudgetManager.Domain.Enums;
using BudgetManager.Domain.Models;

namespace BudgetManager.Domain.Services;

public static class AllocationCalculator
{
    private const decimal Whole = 10_000m; // 100% in hundredths of a percent
    private const decimal CentsCap = Constants.MaxMoneyAmount * 100 + 1; // one cent more than any valid amount


    public static decimal Minimum(IEnumerable<AllocationRule> rules)
    {
        var need = 0m; // cents
        var run = 0m; // hundredths of a percent of the run of percent steps being walked
        foreach (var rule in rules.OrderByDescending(x => x.Sequence))
        {
            if (rule.Type == AllocationType.Percent)
            {
                run += rule.Value * 100;
                continue;
            }

            need = BeforeRun(need, run);
            run = 0;
            if (rule.Type == AllocationType.Fixed)
            {
                need = Math.Min(need + rule.Value * 100, CentsCap);
            }
        }

        return BeforeRun(need, run) / 100;
    }

    private static decimal BeforeRun(decimal need, decimal run)
        => need == 0 || run == 0 ? need
            : run >= Whole ? CentsCap
            : Math.Min(decimal.Floor((need - 1) * Whole / (Whole - run)) + 1, CentsCap);

    /// <summary>
    /// What each step of a budget's allocation template gives its fund.
    /// </summary>
    public static IReadOnlyList<FundAmount> Allocate(decimal income, IEnumerable<AllocationRule> rules)
        => [.. Split(income, rules).Select(x => new FundAmount(x.TargetId, x.Amount))];

    /// <summary>
    /// What each step gives its target, in sequence order.
    /// </summary>
    public static IReadOnlyList<AllocationShare> Split(decimal income, IEnumerable<AllocationRule> rules)
    {
        if (income <= 0)
        {
            return [];
        }

        var ordered = rules.OrderBy(x => x.Sequence).ToArray();
        if (income < Minimum(ordered))
        {
            throw new ArgumentOutOfRangeException(nameof(income), income, "Income is below the allocation's minimum.");
        }

        var remaining = income;
        var runBase = income;
        AllocationType? previous = null;
        var shares = new List<AllocationShare>(ordered.Length);
        foreach (var rule in ordered)
        {
            if (rule.Type == AllocationType.Percent && previous != AllocationType.Percent)
            {
                runBase = remaining;
            }
            previous = rule.Type;

            var amount = rule.Type switch
            {
                AllocationType.Fixed => rule.Value,
                AllocationType.Percent => Math.Min(remaining, decimal.Round(runBase * rule.Value / 100, Constants.MoneyDecimalPlaces, MidpointRounding.ToZero)),
                _ => remaining
            };
            remaining -= amount;

            if (amount > 0)
            {
                shares.Add(new AllocationShare(rule.TargetId, amount));
            }
        }

        return shares;
    }
}
