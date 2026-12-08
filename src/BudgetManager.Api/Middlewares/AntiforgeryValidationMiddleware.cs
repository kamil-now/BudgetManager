using Microsoft.AspNetCore.Antiforgery;

namespace BudgetManager.Api.Middlewares;

public class AntiforgeryValidationMiddleware(RequestDelegate next, IAntiforgery antiforgery)
{
    public async Task InvokeAsync(HttpContext context)
    {
        if (!await antiforgery.IsRequestValidAsync(context))
        {
            context.Response.ContentType = "text/plain";
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            await context.Response.WriteAsync("The antiforgery token is missing or invalid.");
            return;
        }

        await next(context);
    }
}
