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
    /// What each step gives its fund, in sequence order.
    /// </summary>
    public static IReadOnlyList<FundAmount> Allocate(decimal income, IEnumerable<AllocationRule> rules)
    {
        var ordered = rules.OrderBy(x => x.Sequence).ToArray();

        // a step that takes money back makes it a move between funds: every step is a fixed amount and the income does not matter
        if (ordered.Any(x => x.Value < 0))
        {
            return [.. ordered.Where(x => x.Value != 0).Select(x => new FundAmount(x.FundId, x.Value))];
        }

        if (income <= 0)
        {
            return [];
        }

        if (income < Minimum(ordered))
        {
            throw new ArgumentOutOfRangeException(nameof(income), income, "Income is below the allocation's minimum.");
        }

        var remaining = income;
        var runBase = income;
        var shares = new List<FundAmount>(ordered.Length);
        foreach (var rule in ordered)
        {
            var amount = rule.Type switch
            {
                AllocationType.Fixed => rule.Value,
                AllocationType.Percent => Math.Min(remaining, decimal.Round(runBase * rule.Value / 100, Constants.MoneyDecimalPlaces, MidpointRounding.ToZero)),
                _ => remaining
            };
            remaining -= amount;
            if (rule.Type != AllocationType.Percent)
            {
                runBase = remaining;
            }

            if (amount > 0)
            {
                shares.Add(new FundAmount(rule.FundId, amount));
            }
        }

        return shares;
    }
}
