using BudgetManager.Domain.Entities;

namespace BudgetManager.Application.Models;

public record CurrentUserDTO(string Name, string Email)
{
    public static CurrentUserDTO Of(User user) => new(user.Name ?? user.Email, user.Email);
}
