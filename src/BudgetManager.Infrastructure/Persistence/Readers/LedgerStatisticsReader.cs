using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Models;
using BudgetManager.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace BudgetManager.Infrastructure.Persistence.Readers;

public sealed class LedgerStatisticsReader(ApplicationDbContext dbContext) : ILedgerStatisticsReader
{
    public async Task<LedgerStatisticsDTO?> ReadAsync(Guid ledgerId, LedgerStatisticsFiltersDTO filters, CancellationToken cancellationToken = default)
    {
        var structure = await dbContext.Ledgers
            .AsNoTracking()
            .Where(x => x.Id == ledgerId)
            .Select(x => new
            {
                Accounts = x.Accounts
                    .OrderBy(a => a.Sequence)
                    .ThenBy(a => a.Name)
                    .Select(a => new { a.Id, a.Name, a.IsArchived })
                    .ToList(),
                Budgets = x.Budgets
                    .OrderBy(b => b.Sequence)
                    .ThenBy(b => b.Name)
                    .Select(b => new
                    {
                        b.Id,
                        b.Name,
                        Funds = b.Funds
                            .OrderBy(f => f.Sequence)
                            .Select(f => new { f.Id, f.Name, f.IsArchived })
                            .ToList()
                    })
                    .ToList()
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (structure is null)
        {
            return null;
        }

        var transactions = Filter(dbContext.AccountTransactions.AsNoTracking(), ledgerId, filters);

        var totals = await transactions
            .GroupBy(x => new { IsIncome = x.Value.Amount > 0, x.Value.Currency })
            .Select(g => new Aggregate(
                g.Key.IsIncome,
                g.Key.Currency,
                g.Sum(x => x.Value.Amount),
                g.Average(x => x.Value.Amount),
                g.Min(x => x.Value.Amount),
                g.Max(x => x.Value.Amount)))
            .ToArrayAsync(cancellationToken);

        var accountTotals = await transactions
            .GroupBy(x => new { x.AccountId, IsIncome = x.Value.Amount > 0, x.Value.Currency })
            .Select(g => new AccountAggregate(
                g.Key.AccountId,
                new Aggregate(
                    g.Key.IsIncome,
                    g.Key.Currency,
                    g.Sum(x => x.Value.Amount),
                    g.Average(x => x.Value.Amount),
                    g.Min(x => x.Value.Amount),
                    g.Max(x => x.Value.Amount))))
            .ToArrayAsync(cancellationToken);

        var from = filters.From;
        var to = filters.To;
        var includeInitial = filters.IncludeInitialBalance;

        var fundTotals = await FundMovement.Create(dbContext)
            .AsNoTracking()
            .Where(x => x.LedgerId == ledgerId && x.Amount != 0)
            .Where(x => to == null || x.Date <= to)
            .GroupBy(x => new { x.FundId, x.Currency })
            .Select(g => new FundAggregate(
                g.Key.FundId,
                g.Key.Currency,
                g.Sum(x => !x.IsSpending && (from == null || x.Date >= from) && (includeInitial || !x.IsInitial) ? x.Amount : 0),
                g.Sum(x => x.IsSpending && (from == null || x.Date >= from) ? x.Amount : 0),
                g.Sum(x => x.Amount)))
            .ToArrayAsync(cancellationToken);

        var accountTotalsById = accountTotals.ToLookup(x => x.AccountId, x => x.Value);
        var fundTotalsById = fundTotals.ToLookup(x => x.FundId);

        var budgets = structure.Budgets
            .Select(budget =>
            {
                var funds = budget.Funds
                    .Where(f => !f.IsArchived || fundTotalsById.Contains(f.Id))
                    .Select(fund => new LedgerStatisticsDTO.FundStatistics(
                        fund.Id,
                        fund.Name,
                        CreateFlows(fundTotalsById[fund.Id])))
                    .ToArray();

                return new LedgerStatisticsDTO.BudgetStatistics(budget.Id, budget.Name, SumFlows(funds.Select(x => x.Flows)), funds);
            })
            .ToArray();

        return new LedgerStatisticsDTO
        {
            TotalIncome = CreateStatistics(totals, isIncome: true),
            TotalExpense = CreateStatistics(totals, isIncome: false),
            Accounts = [.. structure.Accounts
                .Where(a => !a.IsArchived || accountTotalsById.Contains(a.Id))
                .Select(account => new LedgerStatisticsDTO.ItemStatistics(
                    Name: account.Name,
                    Income: CreateStatistics(accountTotalsById[account.Id], isIncome: true),
                    Expense: CreateStatistics(accountTotalsById[account.Id], isIncome: false)))],
            FundTotals = SumFlows(budgets.Select(x => x.Totals)),
            Budgets = budgets
        };
    }

    private static IQueryable<AccountTransaction> Filter(IQueryable<AccountTransaction> transactions, Guid ledgerId, LedgerStatisticsFiltersDTO filters)
        => transactions
            .Where(x => x.Account.LedgerId == ledgerId)
            .Where(x => x.OutTransfer == null || x.OutTransfer.Income.Account.LedgerId != ledgerId)
            .Where(x => x.InTransfer == null || x.InTransfer.Expense.Account.LedgerId != ledgerId)
            .Where(x => x.Value.Amount != 0)
            .Where(x => (filters.From == null || x.Date >= filters.From) && (filters.To == null || x.Date <= filters.To))
            .Where(x => filters.IncludeInitialBalance || !x.IsInitial);

    private static Dictionary<string, LedgerStatisticsDTO.Statistics> CreateStatistics(IEnumerable<Aggregate> aggregates, bool isIncome)
        => aggregates
            .Where(x => x.IsIncome == isIncome)
            .ToDictionary(
                x => x.Currency,
                x => new LedgerStatisticsDTO.Statistics(x.Total, x.Average, x.Min, x.Max));

    private static Dictionary<string, LedgerStatisticsDTO.FundFlow> CreateFlows(IEnumerable<FundAggregate> aggregates)
        => aggregates
            .Select(x => (x.Currency, Flow: new LedgerStatisticsDTO.FundFlow(x.Allocated, x.Spent, x.Allocated + x.Spent, x.Ending)))
            .Where(x => !IsEmpty(x.Flow))
            .ToDictionary(x => x.Currency, x => x.Flow);

    private static Dictionary<string, LedgerStatisticsDTO.FundFlow> SumFlows(IEnumerable<Dictionary<string, LedgerStatisticsDTO.FundFlow>> flows)
        => flows
            .SelectMany(x => x)
            .GroupBy(x => x.Key)
            .Select(g => (Currency: g.Key, Flow: new LedgerStatisticsDTO.FundFlow(
                g.Sum(x => x.Value.Allocated),
                g.Sum(x => x.Value.Spent),
                g.Sum(x => x.Value.NetChange),
                g.Sum(x => x.Value.Ending))))
            .Where(x => !IsEmpty(x.Flow))
            .ToDictionary(x => x.Currency, x => x.Flow);

    private static bool IsEmpty(LedgerStatisticsDTO.FundFlow flow)
        => flow is { Allocated: 0, Spent: 0, NetChange: 0, Ending: 0 };

    internal sealed record Aggregate(bool IsIncome, string Currency, decimal Total, decimal Average, decimal Min, decimal Max);

    internal sealed record AccountAggregate(Guid AccountId, Aggregate Value);

    internal sealed record FundAggregate(Guid FundId, string Currency, decimal Allocated, decimal Spent, decimal Ending);
}
