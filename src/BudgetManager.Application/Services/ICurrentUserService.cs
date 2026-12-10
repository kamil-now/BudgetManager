namespace BudgetManager.Application.Services;

public interface ICurrentUserService
{
    public string? Id { get; }

    public Guid UserId { get; }

    public void SignInAs(Guid userId);

    public void SignOut();
}
