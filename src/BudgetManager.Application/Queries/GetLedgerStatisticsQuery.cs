using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Models;
using BudgetManager.Application.Security;
using BudgetManager.Application.Validators;
using BudgetManager.Domain.Entities;

namespace BudgetManager.Application.Queries;

public record GetLedgerStatisticsQuery(Guid LedgerId, LedgerStatisticsFiltersDTO Filters) : IRequest<LedgerStatisticsDTO?>, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources => [Resource.Of<Ledger>(LedgerId)];
}

public sealed class GetLedgerStatisticsHandler(ILedgerStatisticsReader statisticsReader) : IRequestHandler<GetLedgerStatisticsQuery, LedgerStatisticsDTO?>
{
    public async Task<LedgerStatisticsDTO?> Handle(GetLedgerStatisticsQuery query, CancellationToken cancellationToken)
    {
        query.Filters.From.EnsureValidRange(query.Filters.To);

        return await statisticsReader.ReadAsync(query.LedgerId, query.Filters, cancellationToken);
    }
}
