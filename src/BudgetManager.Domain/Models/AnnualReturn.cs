using BudgetManager.Domain.Entities;

namespace BudgetManager.Domain.Models;

/// <summary>
/// The yearly rate after tax that takes positions from their opening values and dates to their payouts and current or closing values (money-weighted).
/// </summary>
public static class AnnualReturn
{
    private const double DaysPerYear = 365;
    private const double MaxRate = 100;
    private const int Iterations = 100;
    private const double Step = 0.05;

    // The rate is searched as growth, ln(1 + rate); no dated loss has its rate below this bound.
    private const double MinGrowth = -1_000_000;

    /// <summary>
    /// The rate nearest 0%. Null when no position has a value or payout dated after its opening, above 10,000%, and when no rate fits. Needs the <see cref="Position.Payouts"/> loaded.
    /// </summary>
    public static decimal? PercentOf(IEnumerable<Position> positions)
    {
        var valued = positions.Where(x => ReturnsOf(x).Any(r => r.Date > x.OpenedOn)).ToArray();
        if (valued.Length == 0)
        {
            return null;
        }

        var returns = valued.SelectMany(ReturnsOf).ToArray();
        var gain = returns.Sum(x => x.Amount) - valued.Sum(x => x.OpeningValue.Amount);
        if (gain == 0)
        {
            return 0;
        }

        var start = valued.Min(x => x.OpenedOn);
        (double Amount, double Years)[] flows =
        [
            .. valued.Select(x => (-(double)x.OpeningValue.Amount, YearsBetween(start, x.OpenedOn))),
            .. returns.Where(x => x.Amount != 0).Select(x => ((double)x.Amount, YearsBetween(start, x.Date)))
        ];

        if ((gain > 0 ? GrowthOfGain(flows) : GrowthOfLoss(flows)) is { } growth)
        {
            return Math.Round((decimal)((Math.Exp(growth) - 1) * 100), 2);
        }

        // a payout on an opening day only lowers what was put in that day
        var isTotalLoss = flows.GroupBy(x => x.Years).All(x => x.Sum(f => f.Amount) <= 0);
        return isTotalLoss ? -100 : null;
    }

    private static double? GrowthOfGain((double Amount, double Years)[] flows)
    {
        var max = Math.Log(1 + MaxRate);
        return PresentValue(flows, max) > 0 ? null : Bisect(flows, 0, max);
    }

    /* The steps widen below -1, where the rate is already under -63%. */
    private static double? GrowthOfLoss((double Amount, double Years)[] flows)
    {
        var high = 0.0;
        for (var low = -Step; low >= MinGrowth; low -= Step * Math.Max(1, -low))
        {
            if (PresentValue(flows, low) > 0)
            {
                return Bisect(flows, low, high);
            }
            high = low;
        }
        return null;
    }

    /* The present value is positive at low and not at high. */
    private static double Bisect((double Amount, double Years)[] flows, double low, double high)
    {
        for (var i = 0; i < Iterations; i++)
        {
            var middle = (low + high) / 2;
            if (PresentValue(flows, middle) > 0)
            {
                low = middle;
            }
            else
            {
                high = middle;
            }
        }
        return low;
    }

    private static double YearsBetween(DateTimeOffset from, DateTimeOffset to) => (to - from).TotalDays / DaysPerYear;

    private static (decimal Amount, DateTimeOffset Date)[] ReturnsOf(Position position)
        => [(NetValueOf(position), ValueDateOf(position)), .. position.AllPayouts().Select(x => (x.Amount, x.Date))];

    // The value of an open position still holds on the day of a later payout.
    private static DateTimeOffset ValueDateOf(Position position)
        => position.IsClosed
            ? position.LastValueDate!.Value
            : position.AllPayouts().Select(x => x.Date).Append(position.LastValueDate ?? position.OpenedOn).Max();

    private static decimal NetValueOf(Position position)
    {
        var value = position.LastValue ?? position.OpeningValue.Amount;
        var gain = value - position.OpeningValue.Amount;
        var tax = gain > 0 ? gain * (position.TaxPercent ?? 0) / 100 : 0;
        return value - tax;
    }

    /* Only the sign matters, so every factor is divided by the largest one, which keeps them from overflowing. */
    private static double PresentValue((double Amount, double Years)[] flows, double growth)
    {
        var largest = flows.Max(x => -x.Years * growth);
        return flows.Sum(x => x.Amount * Math.Exp((-x.Years * growth) - largest));
    }
}
