using BudgetManager.Application.Configuration;
using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Services;
using BudgetManager.Application.Validators;
using BudgetManager.Infrastructure.Auth.Models;
using BudgetManager.Infrastructure.Auth.Services;
using BudgetManager.Infrastructure.Configuration;
using BudgetManager.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Xunit.Microsoft.DependencyInjection;
using Xunit.Microsoft.DependencyInjection.Abstracts;

namespace BudgetManager.IntegrationTests.Application;

public class ApplicationFixture : TestBedFixture
{
    protected override void AddServices(IServiceCollection services, IConfiguration? configuration)
    {
        var connectionString = TestDatabase.CreateMigratedDatabase();
        services.AddDbContext<ApplicationDbContext>(options =>
          options
            .UseNpgsql(connectionString)
            .UseLoggerFactory(LoggerFactory.Create(builder => builder.AddConsole()))
            .EnableSensitiveDataLogging());

        services.AddSingleton<MockCurrentUserService>();
        services.AddSingleton<ICurrentUserService>(s => s.GetService<MockCurrentUserService>()!);

        services.AddSingleton<IPasswordHasher, BCryptPasswordHasher>();
        services.AddOptions();
        services.AddSingleton<IRegistrationAllowlist, FileRegistrationAllowlist>();
        services.AddSingleton<ISessionTokenGenerator>(new SessionTokenGenerator(Options.Create(new SessionSettings(30))));

        services.AddScoped<IRepository, Repository>();
        services.UseMediator();
    }

    protected override ValueTask DisposeAsyncCore()
        => new();

    protected override IEnumerable<TestAppSettings> GetTestAppSettings()
    {
        yield return new() { Filename = "appsettings.Test.json", IsOptional = false };
    }
}

public class MockCurrentUserService : ICurrentUserService
{
    public string? MockUserId { get; set; }
    public string? Id => MockUserId;

    public Guid UserId
    {
        get
        {
            if (!Guid.TryParse(Id, out var userId) || userId == Guid.Empty)
            {
                throw new AuthenticationException($"User ID '{userId}' is invalid.");
            }
            return userId;
        }
    }

    public void SignInAs(Guid userId) => MockUserId = userId.ToString();

    public void SignOut() => MockUserId = null;
}
