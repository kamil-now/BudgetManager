namespace BudgetManager.Application.Services;

public interface ICurrentUserService
{
    public Guid UserId { get; }

    public void SignInAs(Guid userId);

    public void SignOut();
}
