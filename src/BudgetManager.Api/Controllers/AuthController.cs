
using BudgetManager.Api.Configuration;
using BudgetManager.Api.Services;
using BudgetManager.Application.Commands;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BudgetManager.Api.Controllers;

[AllowAnonymous]
[EnableRateLimiting(AuthRateLimit.PolicyName)]
public class AuthController(IMediator mediator) : BaseController
{
    public const string SessionCookiePath = "/api";

    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginCommand command)
    {
        var session = await mediator.Send(command);
        Response.Cookies.Append(
            SessionAuthenticationHandler.CookieName,
            session.Token,
            SessionCookieOptions(command.RememberMe ? session.ExpiresAt : null));
        HttpContext.User = SessionAuthenticationHandler.PrincipalOf(session.UserId);
        return Ok(session.User);
    }

    [HttpPost("logout")]
    [EnableRateLimiting(LogoutRateLimit.PolicyName)]
    public async Task<IActionResult> Logout()
    {
        await mediator.Send(new LogoutCommand(Request.Cookies[SessionAuthenticationHandler.CookieName]));
        Response.Cookies.Delete(SessionAuthenticationHandler.CookieName, SessionCookieOptions(null));
        HttpContext.User = SessionAuthenticationHandler.Anonymous();
        return NoContent();
    }

    [HttpPost("register")]
    public async Task<IActionResult> Register([FromBody] CreateUserCommand command)
    {
        var user = await mediator.Send(command);
        return Ok(user.Id);
    }

    [HttpPost("demo")]
    [EnableRateLimiting(DemoRateLimit.PolicyName)] // replaces the class-level policy
    public async Task<IActionResult> Demo()
    {
        var session = await mediator.Send(new CreateDemoUserCommand());
        Response.Cookies.Append(SessionAuthenticationHandler.CookieName, session.Token, SessionCookieOptions(session.ExpiresAt));
        return Ok(session.User);
    }

    private static CookieOptions SessionCookieOptions(DateTimeOffset? expires) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = SessionCookiePath,
        Expires = expires,
    };
}
