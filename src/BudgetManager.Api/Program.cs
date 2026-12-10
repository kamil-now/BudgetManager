using System.Threading.RateLimiting;
using BudgetManager.Api.Configuration;
using BudgetManager.Api.Middlewares;
using BudgetManager.Api.Services;
using BudgetManager.Application.Configuration;
using BudgetManager.Application.Services;
using BudgetManager.Infrastructure.Configuration;
using BudgetManager.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;
using Scalar.AspNetCore;
using Serilog;

Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateBootstrapLogger();

try
{
    const string antiforgerySchemeName = "Antiforgery";
    var builder = WebApplication.CreateBuilder(args);

    builder.Host.UseSerilog((ctx, config) => config.ReadFrom.Configuration(ctx.Configuration));

    builder.Services.AddOpenApi(options =>
    {
        options.AddOperationTransformer((operation, context, ct) =>
        {
            var hasAuthorize = context.Description.ActionDescriptor.EndpointMetadata
                .OfType<IAuthorizeData>()
                .Any();

            if (hasAuthorize && operation.Responses is not null)
            {
                operation.Responses["401"] = new OpenApiResponse { Description = "Unauthorized" };
            }

            return Task.CompletedTask;
        });
        options.AddDocumentTransformer((document, context, ct) =>
        {
            document.Info = new()
            {
                Version = "v1",
                Title = "Budget API",
                Description = File.Exists("./Assets/api-description.html") ? File.ReadAllText("./Assets/api-description.html") : "",
                Contact = new OpenApiContact
                {
                    Email = builder.Configuration["Contact"]
                }
            };
            document.Components ??= new OpenApiComponents();
            document.Components.SecuritySchemes = new Dictionary<string, IOpenApiSecurityScheme>
            {
                [antiforgerySchemeName] = new OpenApiSecurityScheme
                {
                    Type = SecuritySchemeType.ApiKey,
                    In = ParameterLocation.Header,
                    Name = AntiforgeryTokenMiddleware.HeaderName,
                }
            };
            return Task.CompletedTask;
        });
    });

    builder.Services.AddAuthentication(SessionAuthenticationHandler.SchemeName)
        .AddScheme<AuthenticationSchemeOptions, SessionAuthenticationHandler>(SessionAuthenticationHandler.SchemeName, null);
    builder.Services.AddAuthorization();
    builder.Services.UseBudgetManagerAuth(builder.Configuration);

    builder.Services.AddAntiforgery(options =>
    {
        options.HeaderName = AntiforgeryTokenMiddleware.HeaderName;
        options.Cookie.SameSite = SameSiteMode.Strict;
    });
    var dataProtectionKeysPath = builder.Configuration["DataProtection:KeysPath"];
    if (!string.IsNullOrEmpty(dataProtectionKeysPath))
    {
        builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(dataProtectionKeysPath));
    }

    builder.Services.AddHttpContextAccessor();
    builder.Services.AddScoped<ICurrentUserService, HttpContextUserService>();

    builder.Services.UseMediator();
    builder.Services.UsePostgreSQL(builder.Configuration);

    builder.Services.AddControllers();

    // the UI's nginx proxies /api, so the client address arrives in X-Forwarded-For; only trust it from private networks so a client reaching the API directly cannot spoof it
    builder.Services.Configure<ForwardedHeadersOptions>(options =>
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse("10.0.0.0/8"));
        options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse("172.16.0.0/12"));
        options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse("192.168.0.0/16"));
    });

    builder.Services.Configure<AuthRateLimit>(builder.Configuration.GetSection(AuthRateLimit.SectionName));
    builder.Services.Configure<LogoutRateLimit>(builder.Configuration.GetSection(LogoutRateLimit.SectionName));
    builder.Services.Configure<DemoRateLimit>(builder.Configuration.GetSection(DemoRateLimit.SectionName));
    builder.Services.AddSingleton<DemoGlobalLimiter>();
    builder.Services.AddRateLimiter(options =>
    {
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        options.AddPolicy(AuthRateLimit.PolicyName, context =>
        {
            var limit = context.RequestServices.GetRequiredService<IOptions<AuthRateLimit>>().Value;
            return PerClientLimiter(context, limit.PermitLimit, limit.WindowSeconds);
        });
        options.AddPolicy(LogoutRateLimit.PolicyName, context =>
        {
            var limit = context.RequestServices.GetRequiredService<IOptions<LogoutRateLimit>>().Value;
            return PerClientLimiter(context, limit.PermitLimit, limit.WindowSeconds);
        });
        // a demo start writes about 1000 rows: a limit per IP, chained with one limit for all clients together
        options.AddPolicy(DemoRateLimit.PolicyName, context =>
        {
            var limit = context.RequestServices.GetRequiredService<IOptions<DemoRateLimit>>().Value;
            var global = context.RequestServices.GetRequiredService<DemoGlobalLimiter>().Limiter;
            return RateLimitPartition.Get(
                context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => RateLimiter.CreateChained(
                    new FixedWindowRateLimiter(new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = limit.PermitLimit,
                        Window = TimeSpan.FromSeconds(limit.WindowSeconds),
                        QueueLimit = 0,
                    }),
                    global));
        });

        static RateLimitPartition<string> PerClientLimiter(HttpContext context, int permitLimit, int windowSeconds)
            => FixedWindow(context.Connection.RemoteIpAddress?.ToString() ?? "unknown", permitLimit, windowSeconds);

        static RateLimitPartition<string> FixedWindow(string key, int permitLimit, int windowSeconds)
            => RateLimitPartition.GetFixedWindowLimiter(
                key,
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = permitLimit,
                    Window = TimeSpan.FromSeconds(windowSeconds),
                    QueueLimit = 0,
                });
    });

    var app = builder.Build();

    app.UseForwardedHeaders();

    app.UseSerilogRequestLogging();

    app.UseAuthentication();
    app.UseMiddleware<AntiforgeryTokenMiddleware>();
    app.UseAuthorization();
    app.UseMiddleware<AntiforgeryValidationMiddleware>();

    app.UseRateLimiter();

    if (builder.Configuration.GetValue<bool>("RunDatabaseMigrationsOnStartup"))
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        db.Database.Migrate();
    }

    app.UseCors();

    app.UseStaticFiles(
      new StaticFileOptions
      {
          FileProvider = new PhysicalFileProvider(
          Path.Combine(builder.Environment.ContentRootPath, "Assets")
          ),
          RequestPath = "/Assets"
      }
    );

    if (!app.Environment.IsProduction())
    {
        app.MapOpenApi();
        app.MapScalarApiReference(options => options.AddPreferredSecuritySchemes(antiforgerySchemeName).EnablePersistentAuthentication());
    }

    app.UseHttpsRedirection();

    app.MapControllers().RequireAuthorization();

    app.UseMiddleware<ExceptionHandlingMiddleware>();

    app.MapGet("/", (HttpContext context) => context.Response.Redirect("/scalar", true)).ExcludeFromDescription();

    app.Run();

}
catch (Exception ex)
{
    Log.Fatal(ex, "Application failed to start");
}
finally
{
    await Log.CloseAndFlushAsync();
}
public partial class Program { } // for testing purposes
