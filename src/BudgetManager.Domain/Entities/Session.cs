namespace BudgetManager.Domain.Entities;

public class Session : Entity
{
    public required Guid UserId { get; set; }
    public required string TokenHash { get; set; }
    public required DateTimeOffset ExpiresAt { get; set; }
    public required bool Persistent { get; set; }

    public User User { get; set; } = null!;
}
