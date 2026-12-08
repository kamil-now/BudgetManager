using System.Security.Claims;
using System.Text.Encodings.Web;
using BudgetManager.Application.Interfaces;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace BudgetManager.Api.Services;

public class SessionAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    ISessionTokenGenerator sessionTokens,
    ISessionReader sessions) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "Session";
    public const string CookieName = "budget-manager.session";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var token = Request.Cookies[CookieName];
        if (string.IsNullOrEmpty(token))
        {
            return AuthenticateResult.NoResult();
        }

        var userId = await sessions.ReadUserIdAsync(sessionTokens.Hash(token), DateTimeOffset.UtcNow, Context.RequestAborted);
        if (userId == null)
        {
            return AuthenticateResult.Fail("The session expired or was ended.");
        }

        return AuthenticateResult.Success(new AuthenticationTicket(PrincipalOf(userId.Value), SchemeName));
    }

    public static ClaimsPrincipal PrincipalOf(Guid userId)
        => new(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, userId.ToString())], SchemeName));

    public static ClaimsPrincipal Anonymous() => new(new ClaimsIdentity());
}
