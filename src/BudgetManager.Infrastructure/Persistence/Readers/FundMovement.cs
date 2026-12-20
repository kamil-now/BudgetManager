namespace BudgetManager.Infrastructure.Persistence.Readers;

internal sealed class FundMovement
{
    public Guid FundId { get; init; }
    public Guid BudgetId { get; init; }
    public Guid LedgerId { get; init; }
    public string Currency { get; init; } = null!;
    public decimal Amount { get; init; }
    public DateTimeOffset Date { get; init; }
    public bool IsInitial { get; init; }
    public bool IsSpending { get; init; }

    public static IQueryable<FundMovement> Create(ApplicationDbContext dbContext)
        => dbContext.FundTransactions
            .Select(x => new FundMovement
            {
                FundId = x.FundId,
                BudgetId = x.Fund.BudgetId,
                LedgerId = x.Fund.Budget.LedgerId,
                Currency = x.Allocation.Currency,
                Amount = x.Amount,
                Date = x.Allocation.Date,
                IsInitial = x.Allocation.IsInitial,
                IsSpending = false
            })
            .Concat(dbContext.AccountTransactions
                .Where(x => x.FundId != null)
                .Select(x => new FundMovement
                {
                    FundId = x.FundId!.Value,
                    BudgetId = x.Fund!.BudgetId,
                    LedgerId = x.Fund.Budget.LedgerId,
                    Currency = x.Value.Currency,
                    Amount = x.Value.Amount,
                    Date = x.Date,
                    IsInitial = false,
                    IsSpending = true
                }));
}
