using System.Security.Claims;
using System.Text.Encodings.Web;
using BudgetManager.Application.Interfaces;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Interfaces;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace BudgetManager.Api.Services;

public class SessionAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    ISessionTokenGenerator sessionTokens,
    IRepository repository) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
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

        var hash = sessionTokens.Hash(token);
        var now = DateTimeOffset.UtcNow;
        var session = (await store.GetAsync<Session>(x => x.TokenHash == hash && x.ExpiresAt > now, Context.RequestAborted)).SingleOrDefault();
        if (session == null)
        {
            return AuthenticateResult.Fail("The session expired or was ended.");
        }

        return AuthenticateResult.Success(new AuthenticationTicket(PrincipalOf(session.UserId), SchemeName));
    }

    public static ClaimsPrincipal PrincipalOf(Guid userId)
        => new(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, userId.ToString())], SchemeName));

    public static ClaimsPrincipal Anonymous() => new(new ClaimsIdentity());
}
