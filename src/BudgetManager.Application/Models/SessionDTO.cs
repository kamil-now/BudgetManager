namespace BudgetManager.Application.Models;

public record SessionDTO(string Token, DateTimeOffset ExpiresAt, Guid UserId, CurrentUserDTO User);
