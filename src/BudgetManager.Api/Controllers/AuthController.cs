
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
    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginCommand command)
    {
        var session = await mediator.Send(command);
        SessionCookie.SignIn(HttpContext, session, command.RememberMe ? session.ExpiresAt : null);
        return Ok(session.User);
    }

    [HttpPost("logout")]
    [EnableRateLimiting(LogoutRateLimit.PolicyName)]
    public async Task<IActionResult> Logout()
    {
        if (Request.Cookies[SessionAuthenticationHandler.CookieName] is { Length: > 0 } token)
        {
            await mediator.Send(new LogoutCommand(token));
        }
        Response.Cookies.Delete(SessionAuthenticationHandler.CookieName, SessionCookie.Options(null));
        HttpContext.User = SessionAuthenticationHandler.Anonymous();
        return NoContent();
    }

    [HttpPost("register")]
    public async Task<IActionResult> Register([FromBody] CreateUserCommand command)
    {
        var id = await mediator.Send(command);
        return CreatedAtAction(nameof(UsersController.GetMe), "Users", null, id);
    }
}
