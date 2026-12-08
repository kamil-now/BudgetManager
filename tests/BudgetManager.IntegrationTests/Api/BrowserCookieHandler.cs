using System.Net;
using BudgetManager.Api.Middlewares;
using Microsoft.AspNetCore.Http;

namespace BudgetManager.IntegrationTests.Api;

/// <summary>Sends the antiforgery header as the UI does; chain it in front of a <c>CookieContainerHandler</c> over <see cref="Cookies"/>.</summary>
public sealed class BrowserCookieHandler : DelegatingHandler
{
    public CookieContainer Cookies { get; } = new();

    public void Clear()
    {
        foreach (Cookie cookie in Cookies.GetAllCookies())
        {
            cookie.Expired = true;
        }
    }

    public string? AntiforgeryToken(Uri uri) => Cookies.GetCookies(uri)[AntiforgeryTokenMiddleware.CookieName]?.Value;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var uri = request.RequestUri!;
        if (!HttpMethods.IsGet(request.Method.Method) && !HttpMethods.IsHead(request.Method.Method))
        {
            if (AntiforgeryToken(uri) == null)
            {
                using var tokenRequest = new HttpRequestMessage(HttpMethod.Get, new Uri(uri, "/api/users/me"));
                (await base.SendAsync(tokenRequest, cancellationToken)).Dispose();
            }
            request.Headers.Add(AntiforgeryTokenMiddleware.HeaderName, AntiforgeryToken(uri));
        }

        return await base.SendAsync(request, cancellationToken);
    }
}
