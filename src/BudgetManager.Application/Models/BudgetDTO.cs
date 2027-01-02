using BudgetManager.Domain.Models;

namespace BudgetManager.Application.Models;

public record BudgetDTO
{
    public required Guid Id { get; init; }
    public required Balance Balance { get; init; }
    public required string Name { get; init; }
    public required Guid? SuccessorId { get; init; }
    public required IEnumerable<FundDTO> Funds { get; init; }
    public required IEnumerable<AccountDTO> Accounts { get; init; }
    public required IEnumerable<Position> Positions { get; init; }
    public required IEnumerable<AnnualNetRoi> AnnualNetRois { get; init; }

    public record Position(
        Guid Id,
        Guid AccountId,
        Guid FundId,
        string Name,
        DateTimeOffset OpenedOn,
        Money OpeningValue,
        decimal? LastValue,
        DateTimeOffset? LastValueDate,
        bool IsClosed,
        decimal? TaxPercent,
        decimal? AnnualNetRoi,
        IEnumerable<Payout> Payouts,
        IEnumerable<Domain.Models.Payout> EarlierPayouts);

    public record Payout(Guid Id, Guid AccountId, DateTimeOffset Date, decimal Amount);

    public record AnnualNetRoi(Guid AccountId, string Currency, decimal Percent);
}
