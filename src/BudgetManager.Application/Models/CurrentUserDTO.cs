using BudgetManager.Domain;
using BudgetManager.Domain.Entities;

namespace BudgetManager.Application.Models;

public record CurrentUserDTO(string Name, string Email, DateTimeOffset? ExpiresAt = null)
{
    public static CurrentUserDTO Of(User user) => new(
        user.Name ?? user.Email,
        user.Email,
        user.Email.EndsWith(Constants.DemoEmailSuffix) ? user.CreatedAt.AddHours(Constants.DemoUserLifetimeHours) : null);
}
