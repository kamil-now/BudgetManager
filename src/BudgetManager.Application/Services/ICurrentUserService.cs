namespace BudgetManager.Application.Services;

public interface ICurrentUserService
{
    public string? Id { get; }

    public Guid UserId { get; }
}
