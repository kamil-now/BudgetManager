using BudgetManager.Application.Configuration;
using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Services;
using BudgetManager.Application.Validators;
using BudgetManager.Infrastructure.Auth.Models;
using BudgetManager.Infrastructure.Auth.Services;
using BudgetManager.Infrastructure.Configuration;
using BudgetManager.Infrastructure.Persistence;
using BudgetManager.Infrastructure.Presets;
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
    public string PresetsPath { get; } = Directory.CreateTempSubdirectory("presets-").FullName;

    public ApplicationFixture()
    {
        foreach (var file in Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "presets")))
        {
            File.Copy(file, Path.Combine(PresetsPath, Path.GetFileName(file)));
        }
    }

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

        services.AddSingleton<IPresets>(new JsonPresets(Options.Create(new PresetsSettings { Path = PresetsPath })));

        services.AddScoped<IRepository, Repository>();
        services.UseMediator();
    }

    protected override ValueTask DisposeAsyncCore()
    {
        Directory.Delete(PresetsPath, true);
        return new();
    }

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
