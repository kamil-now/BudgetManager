using System.Linq.Expressions;
using BudgetManager.Domain.Interfaces;
using BudgetManager.Domain.Models;

namespace BudgetManager.Domain.Entities;

public class User : Entity, IAccessControlled<User>
{
    private const string DemoName = "Demo User";
    private const string DemoEmailSuffix = "@demo"; // Constants.EmailRegexp needs a dot after '@', so registration can never take one
    private const int DemoLifetimeHours = 24;

    public string? Name { get; set; }
    public required string Email { get; set; }
    public required string HashedPassword { get; set; }
    public UserPreferences Preferences { get; set; } = new();

    public virtual ICollection<Ledger> Ledgers { get; set; } = [];

    public DateTimeOffset? ExpiresAt => Email.EndsWith(DemoEmailSuffix) ? CreatedAt.AddHours(DemoLifetimeHours) : null;

    public static Expression<Func<User, Guid>> OwnerSelector => x => x.Id;

    public static User CreateDemo(string hashedPassword) => new()
    {
        Name = DemoName,
        Email = $"{Guid.NewGuid():N}{DemoEmailSuffix}",
        HashedPassword = hashedPassword,
        CreatedAt = DateTimeOffset.UtcNow,
    };

    public static Expression<Func<User, bool>> IsExpiredAt(DateTimeOffset time)
    {
        var createdUntil = time.AddHours(-DemoLifetimeHours);
        return x => x.Email.EndsWith(DemoEmailSuffix) && x.CreatedAt <= createdUntil;
    }
}
