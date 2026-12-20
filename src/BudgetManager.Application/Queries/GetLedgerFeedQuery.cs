using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Models;
using BudgetManager.Application.Security;
using BudgetManager.Application.Validators;
using BudgetManager.Domain.Entities;

namespace BudgetManager.Application.Queries;

public record GetLedgerFeedQuery(Guid LedgerId, LedgerFeedFiltersDTO Filters) : IRequest<LedgerFeedPageDTO>, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources => [Resource.Of<Ledger>(LedgerId)];
}

public sealed class GetLedgerFeedHandler(ILedgerFeedReader feedReader) : IRequestHandler<GetLedgerFeedQuery, LedgerFeedPageDTO>
{
    private const int MaxSearchLength = 100;
    private const int MaxFeedLimit = 200;

    public async Task<LedgerFeedPageDTO> Handle(GetLedgerFeedQuery query, CancellationToken cancellationToken)
    {
        var filters = query.Filters;

        filters.From.EnsureValidRange(filters.To);
        filters.Offset.EnsureNonnegative(nameof(filters.Offset));
        if (filters.Limit < 1 || filters.Limit > MaxFeedLimit)
        {
            throw new ValidationException($"Limit must be between 1 and {MaxFeedLimit}.");
        }
        filters.Search?.EnsureNotLongerThan(MaxSearchLength, nameof(filters.Search));
        foreach (var type in filters.Types ?? [])
        {
            if (!Enum.IsDefined(type))
            {
                throw new ValidationException($"Type '{type}' is not valid.");
            }
        }

        return await feedReader.ReadAsync(
            query.LedgerId,
            filters with { Search = string.IsNullOrWhiteSpace(filters.Search) ? null : filters.Search.Trim() },
            cancellationToken);
    }
}
