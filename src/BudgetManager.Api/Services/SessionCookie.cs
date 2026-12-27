using BudgetManager.Application.Models;

namespace BudgetManager.Api.Services;

public static class SessionCookie
{
    public const string Path = "/api";

    /// <summary>
    /// Also sets the user of the request, because the antiforgery token issued with the response belongs to a user.
    /// </summary>
    public static void SignIn(HttpContext context, SessionDTO session, DateTimeOffset? expires)
    {
        context.Response.Cookies.Append(SessionAuthenticationHandler.CookieName, session.Token, Options(expires));
        context.User = SessionAuthenticationHandler.PrincipalOf(session.UserId);
    }

    public static CookieOptions Options(DateTimeOffset? expires) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = Path,
        Expires = expires,
    };
}
