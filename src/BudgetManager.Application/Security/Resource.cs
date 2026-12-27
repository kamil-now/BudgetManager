using System.Linq.Expressions;
using BudgetManager.Application.Interfaces;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Interfaces;

namespace BudgetManager.Application.Security;

public abstract record Resource(Guid Id)
{
    public static Resource Of<T>(Guid id) where T : Entity, IAccessControlled<T> => new Resource<T>(id, T.OwnerSelector);

    public static Resource DemoUser(Guid userId) => new DemoUserResource(userId);

    public abstract Type EntityType { get; }

    public abstract Task<bool> IsAccessibleByAsync(IRepository repository, Guid userId, CancellationToken cancellationToken);
}

public sealed record Resource<T>(Guid Id, Expression<Func<T, Guid>> OwnerSelector) : Resource(Id) where T : Entity
{
    public override Type EntityType => typeof(T);

    public override async Task<bool> IsAccessibleByAsync(IRepository repository, Guid userId, CancellationToken cancellationToken)
        => await repository.TryGetOwnerIdAsync(Id, OwnerSelector, cancellationToken) == userId;
}

public sealed record DemoUserResource(Guid Id) : Resource(Id)
{
    public override Type EntityType => typeof(DemoUser);

    public override async Task<bool> IsAccessibleByAsync(IRepository repository, Guid userId, CancellationToken cancellationToken)
    {
        var demoId = await repository.TryGetDemoIdAsync(userId, cancellationToken);
        return demoId is not null && demoId == await repository.TryGetDemoIdAsync(Id, cancellationToken);
    }
}
