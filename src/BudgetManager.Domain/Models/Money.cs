namespace BudgetManager.Domain.Models;

public sealed record Money(decimal Amount, string Currency)
{
    public override string ToString() => $"{Amount} {Currency}";

    public static Money operator -(Money money) => new(-money.Amount, money.Currency);
}
