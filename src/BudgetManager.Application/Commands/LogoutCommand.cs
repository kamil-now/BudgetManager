using BudgetManager.Application.Security;

namespace BudgetManager.Application.Commands;

/// <summary>
/// Deletes the session of the given token; a missing or unknown token is ignored.
/// </summary>
public record LogoutCommand(string? SessionToken) : IRequest, IAnonymousRequest;
