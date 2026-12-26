using System.Net.Mime;
using System.Text.Json;
using BudgetManager.Api.Configuration;
using BudgetManager.Api.Services;
using BudgetManager.Application.Commands;
using BudgetManager.Application.Models;
using BudgetManager.Application.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BudgetManager.Api.Controllers;

[Authorize]
public class UsersController(IMediator mediator) : BaseController
{
    [HttpGet("me")]
    public async Task<ActionResult> GetMe()
    {
        var user = await mediator.Send(new GetCurrentUserQuery());
        return Ok(user);
    }

    [HttpGet("me/preferences")]
    public async Task<ActionResult> GetPreferences()
    {
        var preferences = await mediator.Send(new GetUserPreferencesQuery());
        return Ok(preferences);
    }

    [HttpGet("me/export")]
    public async Task<ActionResult> ExportData()
    {
        var file = await mediator.Send(new GetUserDataQuery());
        return File(
            JsonSerializer.SerializeToUtf8Bytes(file, UserDataFileDTO.JsonOptions),
            MediaTypeNames.Application.Json,
            $"budget-manager-export-{file.ExportedAt:yyyy-MM-dd}.json");
    }

    [HttpPut("me/preferences")]
    public async Task<ActionResult> UpdatePreferences([FromBody] UpdateUserPreferencesCommand request)
    {
        await mediator.Send(request);
        return NoContent();
    }

    [HttpDelete("me")]
    [EnableRateLimiting(AuthRateLimit.PolicyName)]
    public async Task<ActionResult> DeleteMe([FromBody] DeleteUserCommand request)
    {
        await mediator.Send(request);
        HttpContext.User = SessionAuthenticationHandler.Anonymous();
        return NoContent();
    }
}
