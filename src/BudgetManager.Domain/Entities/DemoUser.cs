namespace BudgetManager.Domain.Entities;

public class DemoUser : Entity
{
    public required Guid DemoId { get; set; }
    public required Guid UserId { get; set; }
    public required string Description { get; set; }
    public required int Sequence { get; set; }
    public required DateTimeOffset ExpiresAt { get; set; }

    public User User { get; set; } = null!;
}
