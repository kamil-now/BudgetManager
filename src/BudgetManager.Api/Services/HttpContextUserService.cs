using System.Security.Claims;
using BudgetManager.Application.Services;
using BudgetManager.Application.Validators;

namespace BudgetManager.Api.Services;

public class HttpContextUserService(IHttpContextAccessor httpContextAccessor) : ICurrentUserService
{
    public Guid UserId
    {
        get
        {
            var id = httpContextAccessor.HttpContext!.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (!Guid.TryParse(id, out var userId))
            {
                throw new AuthenticationException("User ID is invalid.");
            }
            return userId;
        }
    }

    public void SignInAs(Guid userId) => httpContextAccessor.HttpContext!.User = SessionAuthenticationHandler.PrincipalOf(userId);

    public void SignOut() => httpContextAccessor.HttpContext!.User = SessionAuthenticationHandler.Anonymous();
}
