using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Models;
using BudgetManager.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BudgetManager.Infrastructure.Persistence.Readers;

public sealed class LedgerFeedReader(ApplicationDbContext dbContext) : ILedgerFeedReader
{
    public async Task<LedgerFeedPageDTO> ReadAsync(Guid ledgerId, LedgerFeedFiltersDTO filters, CancellationToken cancellationToken = default)
    {
        var rows = Filter(Rows(ledgerId), filters);

        var total = await rows.CountAsync(cancellationToken);

        var page = await rows
            .OrderByDescending(x => x.Date)
            .ThenByDescending(x => x.CreatedAt)
            .ThenByDescending(x => x.Id)
            .Skip(filters.Offset)
            .Take(filters.Limit)
            .ToArrayAsync(cancellationToken);

        var itemIds = page
            .Where(x => x.Type is (int)FeedItemType.Income or (int)FeedItemType.Allocation)
            .Select(x => x.Id)
            .ToArray();

        var fundTransactionsByItem = (await dbContext.FundTransactions
                .AsNoTracking()
                .Where(x => itemIds.Contains(x.Allocation.IncomeId ?? x.AllocationId))
                .OrderBy(x => x.CreatedAt)
                .ThenBy(x => x.Id)
                .Select(x => new
                {
                    ItemId = x.Allocation.IncomeId ?? x.AllocationId,
                    FundTransaction = new FeedFundTransactionDTO(x.Id, x.FundId, x.Fund.Name, x.Fund.BudgetId, x.Fund.Budget.Name, new Money(x.Amount, x.Allocation.Currency))
                })
                .ToArrayAsync(cancellationToken))
            .ToLookup(x => x.ItemId, x => x.FundTransaction);

        return new LedgerFeedPageDTO([.. page.Select(x => ToItem(x, [.. fundTransactionsByItem[x.Id]]))], total, filters.Offset, filters.Limit);
    }

    private static FeedItemDTO ToItem(FeedRow row, IReadOnlyList<FeedFundTransactionDTO> fundTransactions) => new(
        row.Id,
        (FeedItemType)row.Type,
        row.Date,
        row.Title,
        row.AccountId,
        row.AccountName,
        row.TargetAccountId,
        row.TargetAccountName,
        row.BudgetId,
        row.BudgetName,
        row.FundId,
        row.FundName,
        new Money(row.Amount, row.Currency),
        row.ReceivedAmount is { } received && row.ReceivedCurrency is { } currency ? new Money(received, currency) : null,
        row.IsInitial,
        (FeedItemType)row.Type == FeedItemType.Income ? fundTransactions.Sum(x => x.Value.Amount) : 0,
        fundTransactions);

    private IQueryable<FeedRow> Filter(IQueryable<FeedRow> rows, LedgerFeedFiltersDTO filters)
    {
        if (filters.From is { } from)
        {
            rows = rows.Where(x => x.Date >= from);
        }
        if (filters.To is { } to)
        {
            rows = rows.Where(x => x.Date <= to);
        }
        if (filters.Types is { Length: > 0 } types)
        {
            var codes = types.Select(x => (int)x).Distinct().ToArray();
            rows = rows.Where(x => codes.Contains(x.Type));
        }
        if (filters.AccountId is { } accountId)
        {
            rows = rows.Where(x => x.AccountId == accountId || x.TargetAccountId == accountId);
        }
        if (filters.BudgetId is not null || filters.FundId is not null)
        {
            rows = InFundScope(rows, filters.BudgetId, filters.FundId);
        }
        if (filters.Search is { } search)
        {
            var pattern = $"%{EscapeLikePattern(search)}%";
            rows = rows.Where(x =>
                EF.Functions.ILike(x.Title!, pattern, LikeEscape)
                || EF.Functions.ILike(x.AccountName!, pattern, LikeEscape)
                || EF.Functions.ILike(x.TargetAccountName!, pattern, LikeEscape)
                || EF.Functions.ILike(x.BudgetName!, pattern, LikeEscape)
                || EF.Functions.ILike(x.FundName!, pattern, LikeEscape));
        }

        return rows;
    }

    private IQueryable<FeedRow> InFundScope(IQueryable<FeedRow> rows, Guid? budgetId, Guid? fundId)
    {
        var linked = dbContext.FundTransactions.AsQueryable();
        if (budgetId is not null)
        {
            linked = linked.Where(f => f.Fund.BudgetId == budgetId);
        }
        if (fundId is not null)
        {
            linked = linked.Where(f => f.FundId == fundId);
        }

        return rows.Where(x =>
            (x.FundId != null && (budgetId == null || x.BudgetId == budgetId) && (fundId == null || x.FundId == fundId))
            || linked.Any(f => (f.Allocation.IncomeId ?? f.AllocationId) == x.Id));
    }

    private const string LikeEscape = @"\";

    private static string EscapeLikePattern(string value)
        => value.Replace(LikeEscape, LikeEscape + LikeEscape).Replace("%", LikeEscape + "%").Replace("_", LikeEscape + "_");

    /// <summary>
    /// The type codes are the values of <see cref="FeedItemType"/>. Only an allocation can have a zero amount: a move between funds. The ledger parameter is named explicitly, because the default names of interpolated parameters (p0, p1…) collide with the ones EF generates for the composed query.
    /// </summary>
    private IQueryable<FeedRow> Rows(Guid ledgerId)
        => dbContext.Database.SqlQueryRaw<FeedRow>(RowsSql, new NpgsqlParameter("feed_ledger_id", ledgerId));

    private const string RowsSql = """
        SELECT t."Id",
               CASE WHEN t."Amount" > 0 THEN 0 ELSE 1 END AS "Type",
               t."Date",
               t."CreatedAt",
               t."Title",
               t."AccountId",
               a."Name" AS "AccountName",
               NULL::uuid AS "TargetAccountId",
               NULL::text AS "TargetAccountName",
               cf."BudgetId" AS "BudgetId",
               cb."Name" AS "BudgetName",
               t."FundId" AS "FundId",
               cf."Name" AS "FundName",
               t."Amount",
               t."Currency",
               NULL::numeric AS "ReceivedAmount",
               NULL::text AS "ReceivedCurrency",
               t."IsInitial"
        FROM "AccountTransactions" t
        JOIN "Accounts" a ON a."Id" = t."AccountId"
        LEFT JOIN "Funds" cf ON cf."Id" = t."FundId"
        LEFT JOIN "Budgets" cb ON cb."Id" = cf."BudgetId"
        WHERE a."LedgerId" = @feed_ledger_id AND t."Amount" <> 0
          AND NOT EXISTS (SELECT 1 FROM "AccountTransfers" x WHERE x."ExpenseId" = t."Id" OR x."IncomeId" = t."Id")
        UNION ALL
        SELECT tr."Id",
               CASE WHEN e."Currency" = i."Currency" THEN 2 ELSE 3 END,
               i."Date",
               tr."CreatedAt",
               i."Title",
               e."AccountId",
               ea."Name",
               i."AccountId",
               ia."Name",
               NULL, NULL, NULL, NULL,
               -e."Amount",
               e."Currency",
               CASE WHEN e."Currency" <> i."Currency" THEN i."Amount" END,
               CASE WHEN e."Currency" <> i."Currency" THEN i."Currency" END,
               FALSE
        FROM "AccountTransfers" tr
        JOIN "AccountTransactions" e ON e."Id" = tr."ExpenseId"
        JOIN "Accounts" ea ON ea."Id" = e."AccountId"
        JOIN "AccountTransactions" i ON i."Id" = tr."IncomeId"
        JOIN "Accounts" ia ON ia."Id" = i."AccountId"
        WHERE ea."LedgerId" = @feed_ledger_id OR ia."LedgerId" = @feed_ledger_id
        UNION ALL
        SELECT al."Id",
               4,
               al."Date",
               al."CreatedAt",
               al."Title",
               NULL, NULL, NULL, NULL,
               NULL::uuid,
               s."BudgetNames",
               NULL::uuid,
               s."FundNames",
               s."Amount",
               al."Currency",
               NULL, NULL,
               al."IsInitial"
        FROM "Allocations" al
        JOIN LATERAL (
            SELECT SUM(f."Amount") AS "Amount",
                   string_agg(DISTINCT b."Name", ', ') AS "BudgetNames",
                   string_agg(DISTINCT fu."Name", ', ') AS "FundNames"
            FROM "FundTransactions" f
            JOIN "Funds" fu ON fu."Id" = f."FundId"
            JOIN "Budgets" b ON b."Id" = fu."BudgetId"
            WHERE f."AllocationId" = al."Id") s ON TRUE
        WHERE al."LedgerId" = @feed_ledger_id AND al."IncomeId" IS NULL AND s."Amount" IS NOT NULL
        """;

    /// <summary>
    /// The column names of the query have to match the property names.
    /// </summary>
    private sealed class FeedRow
    {
        public Guid Id { get; set; }
        public int Type { get; set; }
        public DateTimeOffset Date { get; set; }
        public DateTimeOffset CreatedAt { get; set; }
        public string? Title { get; set; }
        public Guid? AccountId { get; set; }
        public string? AccountName { get; set; }
        public Guid? TargetAccountId { get; set; }
        public string? TargetAccountName { get; set; }
        public Guid? BudgetId { get; set; }
        public string? BudgetName { get; set; }
        public Guid? FundId { get; set; }
        public string? FundName { get; set; }
        public decimal Amount { get; set; }
        public string Currency { get; set; } = null!;
        public decimal? ReceivedAmount { get; set; }
        public string? ReceivedCurrency { get; set; }
        public bool IsInitial { get; set; }
    }
}
