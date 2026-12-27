using BudgetManager.Api.Configuration;
using BudgetManager.Api.Services;
using BudgetManager.Application.Commands;
using BudgetManager.Application.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BudgetManager.Api.Controllers;

public class DemoController(IMediator mediator) : BaseController
{
    [HttpPost]
    [AllowAnonymous]
    [EnableRateLimiting(DemoConfiguration.PolicyName)]
    public async Task<IActionResult> Start([FromBody] StartDemoCommand command)
    {
        var previousToken = Request.Cookies[SessionAuthenticationHandler.CookieName];
        var session = await mediator.Send(command);
        SessionCookie.SignIn(HttpContext, session, session.ExpiresAt);
        if (previousToken is { Length: > 0 })
        {
            await mediator.Send(new LogoutCommand(previousToken));
        }
        return Ok(session.User);
    }

    [HttpPost("switch")]
    [Authorize]
    public async Task<IActionResult> Switch([FromBody] SwitchDemoUserCommand command)
    {
        var user = await mediator.Send(command);
        HttpContext.User = SessionAuthenticationHandler.PrincipalOf(command.UserId);
        return Ok(user);
    }

    [HttpGet]
    [Authorize]
    public async Task<IActionResult> Get()
    {
        var demo = await mediator.Send(new GetDemoQuery());
        return demo is null ? NoContent() : Ok(demo);
    }
}
