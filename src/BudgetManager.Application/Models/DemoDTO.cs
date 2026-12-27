namespace BudgetManager.Application.Models;

public record DemoDTO(DateTimeOffset ExpiresAt, Guid CurrentUserId, IEnumerable<DemoDTO.User> Users)
{
    public record User(Guid UserId, string Title, string Description);
}
