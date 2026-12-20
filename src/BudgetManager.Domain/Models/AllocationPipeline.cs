using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Enums;

namespace BudgetManager.Domain.Models;

public sealed class AllocationPipeline
{
    private const int MaxAllocationPercent = 100;
    private const decimal Whole = 10_000m; // 100% in hundredths of a percent
    private const decimal CentsCap = Constants.MaxMoneyAmount * 100 + 1; // one cent more than any valid amount

    public IReadOnlyList<Step> Steps { get; }

    /// <summary>
    /// A step that takes money back makes the pipeline a move between funds: every step is a fixed amount and the total does not matter.
    /// </summary>
    public bool TakesBack { get; }

    /// <summary>
    /// The smallest amount that funds every fixed step fully.
    /// </summary>
    public decimal Minimum { get; }

    public AllocationPipeline(IEnumerable<Step> steps)
    {
        Steps = [.. steps.OrderBy(x => x.Sequence)];
        TakesBack = Steps.Any(x => x.Value < 0);

        if (Steps.Count == 0)
        {
            throw new DomainException("Allocation steps cannot be empty.");
        }
        if (Steps.Any(x => x.Type == AllocationStepType.Remainder ? x.Value is not null : x.Value is null))
        {
            throw new DomainException("A fixed or percent allocation step needs a value and the remainder step cannot have one.");
        }
        if (Steps.DistinctBy(x => x.Sequence).Count() != Steps.Count)
        {
            throw new DomainException("Allocation steps must have unique sequences.");
        }
        if (TakesBack && Steps.Any(x => x.Type != AllocationStepType.Fixed))
        {
            throw new DomainException("Allocation steps that take money out of a fund can only be combined with fixed amounts.");
        }
        if (!TakesBack && (Steps[^1].Type != AllocationStepType.Remainder || Steps.SkipLast(1).Any(x => x.Type == AllocationStepType.Remainder)))
        {
            throw new DomainException("The last step, and only the last step, is the remainder.");
        }

        var run = 0m;
        foreach (var step in Steps)
        {
            run = step.Type == AllocationStepType.Percent ? run + step.Value.GetValueOrDefault() : 0;
            if (run > MaxAllocationPercent)
            {
                throw new DomainException("Percent steps in a row share what was left before them, so together they cannot take more than 100%.");
            }
        }

        Minimum = MinimumOf(Steps);
        if (Minimum > Constants.MaxMoneyAmount)
        {
            throw new DomainException("The steps need more than the maximum amount to fund every fixed step.");
        }
    }

    public void EnsureFundsOfLedger(Guid ledgerId, IReadOnlyCollection<Fund> funds)
    {
        var ledgerFundIds = funds.Where(x => x.Budget.LedgerId == ledgerId).Select(x => x.Id).ToHashSet();
        if (Steps.Any(x => !ledgerFundIds.Contains(x.FundId)))
        {
            throw new DomainException("Allocated funds must belong to a budget in the ledger.");
        }
    }

    public IReadOnlyList<FundAmount> Allocate(Money total)
    {
        if (TakesBack)
        {
            return [.. Steps.Where(x => x.Value != 0).Select(x => new FundAmount(x.FundId, x.Value.GetValueOrDefault()))];
        }

        if (total.Amount < Minimum)
        {
            throw new DomainException(FormattableString.Invariant(
                $"Amount {total.Amount:0.##} {total.Currency} is below the allocation's minimum of {Minimum:0.##} {total.Currency}."));
        }
        if (total.Amount <= 0)
        {
            return [];
        }

        var remaining = total.Amount;
        var runBase = total.Amount;
        var shares = new List<FundAmount>(Steps.Count);
        foreach (var step in Steps)
        {
            var amount = step.Type switch
            {
                AllocationStepType.Fixed => step.Value.GetValueOrDefault(),
                AllocationStepType.Percent => Math.Min(remaining, decimal.Round(runBase * step.Value.GetValueOrDefault() / 100, Constants.MoneyDecimalPlaces, MidpointRounding.ToZero)),
                _ => remaining
            };
            remaining -= amount;
            if (step.Type != AllocationStepType.Percent)
            {
                runBase = remaining;
            }

            if (amount > 0)
            {
                shares.Add(new FundAmount(step.FundId, amount));
            }
        }

        return shares;
    }

    public static decimal MinimumOf(IEnumerable<Step> steps)
    {
        var need = 0m; // cents
        var run = 0m; // hundredths of a percent of the run of percent steps being walked
        foreach (var step in steps.OrderByDescending(x => x.Sequence))
        {
            if (step.Type == AllocationStepType.Percent)
            {
                run += step.Value.GetValueOrDefault() * 100;
                continue;
            }

            need = BeforeRun(need, run);
            run = 0;
            if (step.Type == AllocationStepType.Fixed)
            {
                need = Math.Min(need + step.Value.GetValueOrDefault() * 100, CentsCap);
            }
        }

        return BeforeRun(need, run) / 100;
    }

    private static decimal BeforeRun(decimal need, decimal run)
        => need == 0 || run == 0 ? need
            : run >= Whole ? CentsCap
            : Math.Min(decimal.Floor((need - 1) * Whole / (Whole - run)) + 1, CentsCap);
}
