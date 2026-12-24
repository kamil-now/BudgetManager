namespace BudgetManager.Application.Models;

/// <summary>
/// <see cref="Amount"/> is the total the allocation put into funds; a move between funds that takes money back can total below zero.
/// </summary>
public record AllocationDTO(
    Guid Id,
    string Currency,
    decimal Amount,
    DateTimeOffset Date,
    string? Title,
    bool IsInitial,
    IReadOnlyList<AllocationStepDTO> Steps);
