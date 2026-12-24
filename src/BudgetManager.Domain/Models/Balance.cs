using System.Collections.ObjectModel;

namespace BudgetManager.Domain.Models;

public sealed class Balance(IEnumerable<Money> amounts) : ReadOnlyDictionary<string, decimal>(amounts
    .GroupBy(x => x.Currency, x => x.Amount)
    .Where(x => x.Sum() != 0)
    .ToDictionary(x => x.Key, x => x.Sum()))
{
    public static Balance Sum(IEnumerable<Balance> balances)
        => new(balances.SelectMany(x => x).Select(x => new Money(x.Value, x.Key)));
}
