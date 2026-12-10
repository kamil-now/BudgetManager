using System.Security.Claims;
using BudgetManager.Application.Services;
using BudgetManager.Application.Validators;

namespace BudgetManager.Api.Services;

public class HttpContextUserService(IHttpContextAccessor httpContextAccessor) : ICurrentUserService
{
    public string? Id => httpContextAccessor?.HttpContext?.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;

    // The session handler read the id from the session row, so it is trusted as it is.
    public Guid UserId
    {
        get
        {
            if (!Guid.TryParse(Id, out var userId) || userId == Guid.Empty)
            {
                throw new AuthenticationException($"User ID '{userId}' is invalid.");
            }
            return userId;
        }
    }

    public void SignInAs(Guid userId) => httpContextAccessor.HttpContext!.User = SessionAuthenticationHandler.PrincipalOf(userId);

    public void SignOut() => httpContextAccessor.HttpContext!.User = SessionAuthenticationHandler.Anonymous();
}
